using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apex.System;

// Criteria-based and owner-based sharing rules. The share rows they grant
// (RowCause 'Rule') are recalculated whenever access is evaluated or queried.
public static partial class SharingRuntime
{
    private sealed record Party(string Kind, string Name);
    private sealed record Criterion(string Field, string Operation, string[] Values);

    private sealed class Rule
    {
        public string Name;
        public ShareLevel Level;
        public Party To, From;
        public Criterion[] Criteria;
        public Func<bool[], bool> Logic;
        public bool AllOwners;
        public Dictionary<string, ShareLevel> Children = new(StringComparer.OrdinalIgnoreCase);
    }

    private static readonly Dictionary<string, List<Rule>> Rules = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SortedDictionary<string, string> PublicGroups = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SortedDictionary<string, (string Label, string Parent)> Roles = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, ID> RuleRows = new(StringComparer.OrdinalIgnoreCase);
    private static bool recalculating;

    private static IEnumerable<XElement> Kids(XElement e, string name) => e?.Elements().Where(c => c.Name.LocalName == name) ?? Enumerable.Empty<XElement>();
    private static XElement Kid(XElement e, string name) => Kids(e, name).FirstOrDefault();
    private static string Val(XElement e, string name) => Kid(e, name)?.Value.Trim() is { Length: > 0 } v ? v : null;

    private static ShareLevel LevelOf(string text) => text?.ToLowerInvariant() switch
    {
        "read" => ShareLevel.Read, "edit" => ShareLevel.Edit, "all" => ShareLevel.All, _ => ShareLevel.None
    };

    private static string LevelName(ShareLevel level) => level switch { ShareLevel.Read => "Read", ShareLevel.Edit => "Edit", ShareLevel.All => "All", _ => "None" };

    public static void RegisterPublicGroup(string name, string xml) => PublicGroups[name] = Val(XDocument.Parse(xml).Root, "name") ?? name;

    public static void RegisterRole(string name, string xml)
    {
        var root = XDocument.Parse(xml).Root;
        Roles[name] = (Val(root, "name") ?? name, Val(root, "parentRole"));
    }

    public static void RegisterRules(string owner, string xml)
    {
        owner = ProjectNamespace.Local(owner);
        var rules = new List<Rule>();
        foreach (var e in XDocument.Parse(xml).Root.Elements())
        {
            var owned = e.Name.LocalName == "sharingOwnerRules";
            if (!owned && e.Name.LocalName != "sharingCriteriaRules") continue;
            var rule = new Rule
            {
                Name = Val(e, "fullName"),
                Level = LevelOf(Val(e, "accessLevel")),
                To = PartyOf(Kid(e, "sharedTo")),
                From = owned ? PartyOf(Kid(e, "sharedFrom")) : null,
                AllOwners = string.Equals(Val(e, "includeRecordsOwnedByAll"), "true", StringComparison.OrdinalIgnoreCase),
                Criteria = Kids(e, "criteriaItems").Select(c => CriterionOf(owner, c)).ToArray()
            };
            if (rule.To == null || rule.Level == ShareLevel.None) continue;
            if (owned ? rule.From == null : rule.Criteria.Length == 0) continue;
            if (Val(e, "booleanFilter") is { } filter && (rule.Logic = ParseLogic(filter, rule.Criteria.Length)) == null) continue;
            foreach (var child in new[] { "Case", "Contact", "Opportunity" })
                if (LevelOf(Val(Kid(e, "accountSettings"), child.ToLowerInvariant() + "AccessLevel")) is var l and > ShareLevel.None) rule.Children[child] = l;
            foreach (var party in new[] { rule.To, rule.From })
            {
                if (party?.Name == null) continue;
                if (party.Kind == "group") PublicGroups.TryAdd(party.Name, party.Name);
                else if (party.Kind.StartsWith("role", StringComparison.Ordinal)) Roles.TryAdd(party.Name, (party.Name, null));
            }
            rules.Add(rule);
        }
        if (rules.Count > 0) Rules[owner] = rules;
    }

    private static Party PartyOf(XElement e)
    {
        var c = e?.Elements().FirstOrDefault();
        if (c == null) return null;
        var kind = c.Name.LocalName.ToLowerInvariant();
        return kind is "allinternalusers" or "allpartnerusers" or "allcustomerportalusers" or "group" or "queue" or "role" or "roleandsubordinates" or "roleandsubordinatesinternal"
            ? new Party(kind, c.Value.Trim() is { Length: > 0 } v ? v : null) : null;
    }

    private static Criterion CriterionOf(string owner, XElement c)
    {
        var field = Val(c, "field") ?? "";
        if (field.StartsWith(owner + ".", StringComparison.OrdinalIgnoreCase)) field = field[(owner.Length + 1)..];
        field = ProjectNamespace.Local(field);
        var raw = Val(c, "value") ?? "";
        var values = Regex.Matches(raw, "\"([^\"]*)\"|([^,]+)").Select(m => m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value.Trim()).ToArray();
        return new Criterion(field, (Val(c, "operation") ?? "equals").ToLowerInvariant(), values.Length == 0 ? new[] { "" } : values);
    }

    private static Func<bool[], bool> ParseLogic(string text, int count)
    {
        var tokens = Regex.Matches(text.ToUpperInvariant(), @"\d+|AND|OR|NOT|[()]").Select(m => m.Value).ToArray();
        var at = 0;
        string Next() => at < tokens.Length ? tokens[at] : null;
        Func<bool[], bool> Or()
        {
            var left = And();
            while (Next() == "OR") { at++; var l = left; var r = And(); left = v => l(v) || r(v); }
            return left;
        }
        Func<bool[], bool> And()
        {
            var left = Term();
            while (Next() == "AND") { at++; var l = left; var r = Term(); left = v => l(v) && r(v); }
            return left;
        }
        Func<bool[], bool> Term()
        {
            var token = Next() ?? throw new FormatException();
            at++;
            if (token == "NOT") { var inner = Term(); return v => !inner(v); }
            if (token == "(")
            {
                var inner = Or();
                if (Next() != ")") throw new FormatException();
                at++;
                return inner;
            }
            if (!int.TryParse(token, out var n) || n < 1 || n > count) throw new FormatException();
            return v => v[n - 1];
        }
        try { var result = Or(); return at == tokens.Length ? result : null; }
        catch (FormatException) { return null; }
    }

    // ---------- Groups and roles ----------

    private static string Str(SObject r, string f)
    {
        try { return r?.Peek(f)?.ToString(); }
        catch (global::System.Exception) { return null; }
    }

    private static SObject Seed(string type, string id, params (string, object)[] values)
    {
        var row = SchemaCatalog.NewSObject(type);
        row.Id = ID.valueOf(id);
        foreach (var (f, v) in values) if (v != null) row.put(f, v);
        LocalDatabase.StoreHandler(row);
        return row;
    }

    private static readonly ID AllInternal = ID.valueOf("00GORG000000001");

    private static void SeedParties()
    {
        if (Rules.Count == 0 || LocalDatabase.StoreHandler == null) return;
        var n = 0;
        if (PublicGroups.Count > 0 && SecurityRuntime.Stored(ID.valueOf("00GSHR000000001")) == null)
        {
            foreach (var (name, label) in PublicGroups)
            {
                var id = "00GSHR" + (++n).ToString("000000000");
                Seed("Group", id, ("DeveloperName", name), ("Name", label), ("Type", "Regular"), ("DoesIncludeBosses", true));
            }
        }
        if (Roles.Count > 0 && SecurityRuntime.Stored(ID.valueOf("00ESHR000000001")) == null)
        {
            SoqlCompat.Seed?.Invoke("UserRole");
            var ids = CorpusApiRuntime.All("UserRole").Where(r => Str(r, "DeveloperName") != null)
                .GroupBy(r => Str(r, "DeveloperName"), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Id, StringComparer.OrdinalIgnoreCase);
            var made = new List<(SObject Row, string Parent)>();
            n = 0;
            foreach (var (name, (label, parent)) in Roles)
            {
                if (ids.ContainsKey(name)) continue;
                var row = Seed("UserRole", "00ESHR" + (++n).ToString("000000000"), ("DeveloperName", name), ("Name", label));
                ids[name] = row.Id;
                made.Add((row, parent));
            }
            foreach (var (row, parent) in made)
                if (parent != null && ids.TryGetValue(parent, out var p)) row.put("ParentRoleId", p);
        }
    }

    private static ID GroupFor(Party party)
    {
        var groups = CorpusApiRuntime.All("Group").ToList();
        ID Find(Func<SObject, bool> match) => groups.FirstOrDefault(match)?.Id;
        ID Make(string type, string name, string label, ID related)
        {
            var n = 1;
            while (SecurityRuntime.Stored(ID.valueOf("00GSYS" + n.ToString("000000000"))) != null) n++;
            return Seed("Group", "00GSYS" + n.ToString("000000000"), ("Type", type), ("DeveloperName", name), ("Name", label), ("RelatedId", related)).Id;
        }
        bool Is(SObject g, string type) => SecurityRuntime.Same(Str(g, "Type"), type);
        bool Named(SObject g) => SecurityRuntime.Same(Str(g, "DeveloperName"), party.Name);
        switch (party.Kind)
        {
            case "allinternalusers":
                return Find(g => Is(g, "Organization")) ?? Seed("Group", AllInternal.to15(), ("DeveloperName", "AllInternalUsers"), ("Type", "Organization")).Id;
            case "allpartnerusers":
                return Find(g => Is(g, "PRMOrganization")) ?? Make("PRMOrganization", "AllPartnerUsers", null, null);
            case "allcustomerportalusers":
                return Find(g => Is(g, "AllCustomerPortal")) ?? Make("AllCustomerPortal", "AllCustomerPortalUsers", null, null);
            case "group":
                return Find(g => Named(g) && Str(g, "Type") is null or "Regular");
            case "queue":
                RecipesCompat.Prepare("SELECT Id FROM Group");
                return CorpusApiRuntime.All("Group").FirstOrDefault(g => Named(g) && Is(g, "Queue"))?.Id;
        }
        var role = CorpusApiRuntime.All("UserRole").FirstOrDefault(r => SecurityRuntime.Same(Str(r, "DeveloperName"), party.Name));
        if (role == null) return null;
        var kind = party.Kind switch { "role" => "Role", "roleandsubordinates" => "RoleAndSubordinates", _ => "RoleAndSubordinatesInternal" };
        return Find(g => Is(g, kind) && Id(g, "RelatedId") == role.Id) ?? Make(kind, party.Name, Str(role, "Name"), role.Id);
    }

    private static string UserKind(ID user)
    {
        var u = SecurityRuntime.Stored(user);
        var type = Str(u, "UserType") ?? Str(SecurityRuntime.Stored(Id(u, "ProfileId")), "UserType");
        return string.IsNullOrEmpty(type) ? "Standard" : type;
    }

    private static bool IsInternal(ID user) => UserKind(user) is "Standard" or "AutomatedProcess" or "CsnOnly";

    private static bool BuiltInMember(string type, ID user) => type switch
    {
        "Organization" => IsInternal(user),
        "PRMOrganization" => UserKind(user) == "PowerPartner",
        "AllCustomerPortal" => UserKind(user) is "CspLitePortal" or "PowerCustomerSuccess" or "CustomerSuccess",
        _ => false
    };

    // ---------- Evaluation ----------

    private static bool HasRules(Model model) =>
        Rules.Count > 0 && model is { Kind: Kind.Owned } && (Rules.ContainsKey(model.Name)
            || (model.Name is "Case" or "Contact" or "Opportunity" && Rules.TryGetValue("Account", out var a) && a.Any(r => r.Children.ContainsKey(model.Name))));

    private static bool Applies(Rule rule, SObject record, Dictionary<Party, ID> parties, Dictionary<ID, Viewer> owners)
    {
        var owner = Id(record, "OwnerId");
        if (rule.From != null)
        {
            if (owner == null || !parties.TryGetValue(rule.From, out var from)) return false;
            if (owner == from) return true;
            if (owner.to15().StartsWith("00G", StringComparison.Ordinal)) return false;
            if (!owners.TryGetValue(owner, out var viewer)) owners[owner] = viewer = new Viewer(owner, null);
            return viewer.MemberOf(from);
        }
        // Unless the rule includes all owners, owners without a role are left out.
        if (!rule.AllOwners && owner != null && owner != SecurityRuntime.DefaultUserId && Id(SecurityRuntime.Stored(owner), "UserRoleId") == null) return false;
        var results = rule.Criteria.Select(c => Matches(record, c)).ToArray();
        return rule.Logic?.Invoke(results) ?? results.All(r => r);
    }

    private static bool Matches(SObject record, Criterion c)
    {
        object actual;
        try { actual = record.Peek(c.Field); }
        catch (global::System.Exception) { actual = null; }
        var describe = SecurityRuntime.FieldOf(record.ApiName, c.Field);
        if (actual == null && describe?.getType() == DisplayType.BOOLEAN) actual = false;

        var names = new List<string>();
        if (actual is ID || describe?.getType() == DisplayType.REFERENCE)
        {
            var id = DataCompatRuntime.AsId(actual);
            if (id != null)
            {
                names.Add(id.to15());
                names.Add(id.ToString());
                var target = SecurityRuntime.Stored(id);
                foreach (var f in new[] { "Name", "DeveloperName", "Username" }) if (Str(target, f) is { Length: > 0 } s) names.Add(s);
            }
        }
        var text = actual switch
        {
            null => "",
            bool b => b ? "True" : "False",
            Date d => d.format("yyyy-MM-dd"),
            Datetime t => t.formatGmt("yyyy-MM-dd HH:mm:ss"),
            _ => Convert.ToString(actual, CultureInfo.InvariantCulture) ?? ""
        };
        if (names.Count == 0) names.Add(text);

        bool Eq(string v)
        {
            if (actual is bool flag) return v.ToLowerInvariant() switch { "true" or "1" => flag, "false" or "0" => !flag, _ => false };
            if (SoqlCompat.IsNumber(actual) || actual is Date or Datetime) return Compare(actual, text, v) == 0;
            return names.Any(n => string.Equals(n, v, StringComparison.OrdinalIgnoreCase));
        }
        bool Has(string v) => v.Length > 0 && names.Any(n => n.Contains(v, StringComparison.OrdinalIgnoreCase));
        bool Includes(string v)
        {
            var chosen = text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return v.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).All(chosen.Contains) && chosen.Count > 0;
        }
        int? Cmp() => Compare(actual, text, c.Values[0]);
        return c.Operation switch
        {
            "equals" => c.Values.Any(Eq),
            "notequal" => !c.Values.Any(Eq),
            "contains" => c.Values.Any(Has),
            "notcontain" => !c.Values.Any(Has),
            "startswith" => c.Values.Any(v => names.Any(n => n.StartsWith(v, StringComparison.OrdinalIgnoreCase))),
            "includes" => c.Values.Any(Includes),
            "excludes" => !c.Values.Any(Includes),
            "lessthan" => Cmp() < 0,
            "greaterthan" => Cmp() > 0,
            "lessorequal" => Cmp() <= 0,
            "greaterorequal" => Cmp() >= 0,
            _ => false
        };
    }

    private static int? Compare(object actual, string text, string expected)
    {
        if (actual == null || text.Length == 0 || expected.Length == 0) return null;
        if (SoqlCompat.IsNumber(actual))
            return decimal.TryParse(expected, NumberStyles.Any, CultureInfo.InvariantCulture, out var n) ? SoqlCompat.Number(actual).CompareTo(n) : null;
        if (actual is Date or Datetime)
        {
            var now = global::System.DateTime.Parse(text, CultureInfo.InvariantCulture);
            global::System.DateTime then;
            if (expected.Equals("TODAY", StringComparison.OrdinalIgnoreCase)) then = global::System.DateTime.Parse(Date.today().format("yyyy-MM-dd"), CultureInfo.InvariantCulture);
            else if (!global::System.DateTime.TryParse(expected, CultureInfo.GetCultureInfo("en-US"), DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out then)) return null;
            return actual is Date ? now.Date.CompareTo(then.Date) : now.CompareTo(then);
        }
        return string.Compare(text, expected, StringComparison.OrdinalIgnoreCase);
    }

    private static Dictionary<Party, ID> Parties(IEnumerable<Rule> rules)
    {
        var map = new Dictionary<Party, ID>();
        foreach (var party in rules.SelectMany(r => new[] { r.To, r.From }).Where(p => p != null).Distinct())
            if (GroupFor(party) is { } id) map[party] = id;
        return map;
    }

    // Access each record grants to each group under the rules.
    private static Dictionary<(ID Record, ID Group), (ShareLevel Level, Rule Rule)> Grants(Model model)
    {
        var grants = new Dictionary<(ID, ID), (ShareLevel, Rule)>();
        if (model.Default >= ShareLevel.Edit) return grants;
        SeedParties();
        var owners = new Dictionary<ID, Viewer>();
        void Add(ID record, ID group, ShareLevel level, Rule rule)
        {
            // A rule only opens access beyond the org-wide default.
            if (level <= model.Default) return;
            if (!grants.TryGetValue((record, group), out var old) || level > old.Item1) grants[(record, group)] = (level, rule);
        }
        var records = CorpusApiRuntime.All(model.Name).ToList();
        if (Rules.TryGetValue(model.Name, out var rules))
        {
            var parties = Parties(rules);
            foreach (var record in records)
                foreach (var rule in rules)
                    if (parties.TryGetValue(rule.To, out var to) && Applies(rule, record, parties, owners)) Add(record.Id, to, rule.Level, rule);
        }
        if (model.Name is "Case" or "Contact" or "Opportunity" && Rules.TryGetValue("Account", out var account))
        {
            var inherited = account.Where(r => r.Children.ContainsKey(model.Name)).ToList();
            var parties = Parties(inherited);
            foreach (var record in records)
            {
                if (SecurityRuntime.Stored(Id(record, "AccountId")) is not { } parent) continue;
                foreach (var rule in inherited)
                    if (parties.TryGetValue(rule.To, out var to) && Applies(rule, parent, parties, owners)) Add(record.Id, to, rule.Children[model.Name], null);
            }
        }
        return grants;
    }

    private static bool IsRuleRow(SObject row) => Str(row, "RowCause") is "Rule" or "ImplicitChild";

    private static void Recalculate(Model model)
    {
        if (recalculating || model.Share == null || !HasRules(model) || LocalDatabase.StoreHandler == null) return;
        recalculating = true;
        try
        {
            var grants = Grants(model);
            foreach (var row in CorpusApiRuntime.All(model.Share).Where(IsRuleRow).ToList())
            {
                var key = (Id(row, model.ShareParent), Id(row, "UserOrGroupId"));
                if (key.Item1 != null && key.Item2 != null && grants.Remove(key, out var g)) Fill(row, model, g.Level, g.Rule);
                else LocalDatabase.RemoveHandler?.Invoke(row.Id);
            }
            var prefix = SchemaCatalog.GetType(model.Share).getKeyPrefix();
            foreach (var ((record, group), (level, rule)) in grants)
            {
                var key = model.Share + record.to15() + group.to15();
                if (!RuleRows.TryGetValue(key, out var id)) RuleRows[key] = id = ID.valueOf(prefix + "RUL" + (RuleRows.Count + 1).ToString("000000000"));
                var row = SchemaCatalog.NewSObject(model.Share);
                row.Id = id;
                row.put(model.ShareParent, record);
                row.put("UserOrGroupId", group);
                Fill(row, model, level, rule);
                LocalDatabase.StoreHandler(row);
            }
        }
        finally { recalculating = false; }
    }

    private static void Fill(SObject row, Model model, ShareLevel level, Rule rule)
    {
        row.put(model.ShareAccess, LevelName(level));
        row.put("RowCause", rule == null ? "ImplicitChild" : "Rule");
        if (model.Name == "Account" && rule != null)
            foreach (var child in new[] { "Case", "Contact", "Opportunity" })
                row.put(child + "AccessLevel", LevelName(rule.Children.GetValueOrDefault(child)));
    }

    internal sealed partial class Viewer
    {
        internal bool MemberOf(ID group) => Groups().Contains(group);

        // Managers above a member of the group share that member's access.
        private bool AboveMember(ID group, Dictionary<ID, bool> cache)
        {
            if (Role == null) return false;
            if (cache.TryGetValue(group, out var known)) return known;
            cache[group] = false;
            var target = SecurityRuntime.Stored(group);
            var found = false;
            if (target?.Peek("DoesIncludeBosses") is not false)
            {
                if (Id(target, "RelatedId") is { } related) found = RoleBelow(related);
                else
                    foreach (var m in CorpusApiRuntime.All("GroupMember"))
                    {
                        if (Id(m, "GroupId") != group || Id(m, "UserOrGroupId") is not { } member) continue;
                        if (member.to15().StartsWith("00G", StringComparison.Ordinal) ? AboveMember(member, cache) : Below(member)) { found = true; break; }
                    }
            }
            return cache[group] = found;
        }

        private bool RoleBelow(ID other)
        {
            var at = Id(SecurityRuntime.Stored(other), "ParentRoleId");
            for (var i = 0; at != null && i < 50; i++)
            {
                if (at == Role) return true;
                at = Id(SecurityRuntime.Stored(at), "ParentRoleId");
            }
            return false;
        }

        private void AddRuleShares(Model model, Dictionary<ID, ShareLevel> map)
        {
            if (!HasRules(model)) return;
            var cache = new Dictionary<ID, bool>();
            foreach (var ((record, group), (level, _)) in Grants(model))
            {
                if (map.TryGetValue(record, out var old) && old >= level) continue;
                if (Groups().Contains(group) || AboveMember(group, cache)) map[record] = level;
            }
        }
    }
}
