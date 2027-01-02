using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using M = System.Math;

namespace Apex.System;

// Duplicate rules and matching rules defined in metadata.
public static partial class DuplicateRuleRuntime
{
    private const int MaxMatches = 100;
    private const string DefaultMessage = "Use one of these records?";

    private static readonly global::System.Collections.Generic.List<Rule> Rules = new();
    private static readonly Dictionary<string, MatchRule> MatchRules = new(StringComparer.OrdinalIgnoreCase);
    private static int sequence;

    public static void RegisterMatchingRules(string objectName, string xml)
    {
        var root = XElement.Parse(xml);
        objectName = Read(root, "fullName") ?? objectName;
        foreach (var element in Children(root, "matchingRules"))
        {
            var rule = new MatchRule
            {
                ObjectName = objectName,
                Name = Read(element, "fullName"),
                Active = Is(Read(element, "ruleStatus") ?? "Active", "Active"),
                Items = Children(element, "matchingRuleItems").Select(i => new Item
                {
                    Field = Read(i, "fieldName"),
                    Method = Read(i, "matchingMethod") ?? "Exact",
                    MatchBlanks = Is(Read(i, "blankValueBehavior"), "MatchBlanks")
                }).Where(i => i.Field != null).ToArray()
            };
            rule.Logic = Logic.Parse(Read(element, "booleanFilter"), rule.Items.Length);
            MatchRules[objectName + "." + rule.Name] = rule;
        }
    }

    public static void RegisterDuplicateRule(string fullName, string xml)
    {
        var root = XElement.Parse(xml);
        fullName = Read(root, "fullName") ?? fullName;
        var dot = fullName.IndexOf('.');
        if (dot <= 0) return;
        var rule = new Rule
        {
            ObjectName = fullName.Substring(0, dot),
            Name = fullName.Substring(dot + 1),
            Label = Read(root, "masterLabel"),
            Active = Is(Read(root, "isActive"), "true"),
            Order = int.TryParse(Read(root, "sortOrder"), out var order) ? order : int.MaxValue,
            Message = Read(root, "alertText"),
            EnforceSharing = !Is(Read(root, "securityOption"), "BypassSharingRules"),
            Insert = Action.Of(root, "Insert"),
            Update = Action.Of(root, "Update")
        };
        foreach (var element in Children(root, "duplicateRuleMatchRules").Concat(Children(root, "duplicateRuleMatchingRules")))
        {
            var mapping = Child(element, "objectMapping");
            var link = new Link
            {
                ObjectName = Read(element, "matchRuleSObjectType") ?? Read(mapping, "outputObject") ?? rule.ObjectName,
                Name = Read(element, "matchingRule")
            };
            foreach (var field in Children(mapping, "mappingFields"))
            {
                var input = Read(field, "inputField");
                var output = Read(field, "outputField");
                if (input != null && output != null) link.Map[output] = input;
            }
            rule.Links = rule.Links.Append(link).ToArray();
        }

        var filter = Child(root, "duplicateRuleFilter");
        rule.Filter = Children(filter, "duplicateRuleFilterItems").Select(i =>
        {
            var field = Read(i, "field") ?? "";
            var table = Read(i, "table");
            if (table != null && !field.Contains('.') && (Is(table, "User") || Is(table, "UserRole") || Is(table, "Profile")))
                field = (Is(table, "Profile") ? "User.Profile" : table) + "." + field;
            return (field, Read(i, "operation"), Read(i, "value"));
        }).ToArray();
        rule.FilterLogic = Read(filter, "booleanFilter");

        Rules.RemoveAll(r => Is(r.ObjectName, rule.ObjectName) && Is(r.Name, rule.Name));
        Rules.Add(rule);
        var sorted = Rules.OrderBy(r => r.Order).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        Rules.Clear();
        Rules.AddRange(sorted);
    }

    private static bool Is(string a, string b) => a != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    private static Rule[] ActiveFor(string type) => Rules.Where(r => r.Active && Is(r.ObjectName, type)).ToArray();

    internal static bool HasRules(IEnumerable<SObject> records) =>
        records != null && records.Any(r => r != null && (StandardOnDml(r) || Rules.Count > 0 && Rules.Any(d => d.Active && Is(d.ObjectName, r.ApiName))));

    // ---------- DML ----------

    internal sealed class Pending
    {
        public SObject Record;
        public SObject Old;
        public ID Id;
        public bool Update;
        public Database.DuplicateError Error;
        public Datacloud.DuplicateResult Report;
    }

    internal static bool Enforce(Pending[] rows)
    {
        var batch = new HashSet<ID>(rows.Select(r => r.Id));
        var cache = new Dictionary<string, SObject[]>(StringComparer.OrdinalIgnoreCase);
        var failed = false;
        foreach (var row in rows)
        {
            var rules = EnforcedFor(row.Record);
            if (rules.Length == 0) continue;
            var stored = CorpusApiRuntime.Stored(row.Id) ?? row.Record;
            var header = row.Record.getOptions()?.duplicateRuleHeader;
            foreach (var rule in rules)
            {
                var action = row.Update ? rule.Update : rule.Insert;
                if (row.Update && row.Old != null && !Changed(rule, stored, row.Old)) continue;
                if (!Applies(rule, stored)) continue;
                var result = Evaluate(rule, action, stored, row.Id, batch, cache, header?.runAsCurrentUser == true);
                if (!result.HasMatches) continue;

                // Rules run in sort order and the first one that finds duplicates decides.
                if (action.Block || (action.Alert && header?.allowSave != true))
                {
                    row.Error = new Database.DuplicateError { statusCode = StatusCode.DUPLICATES_DETECTED, message = result.getErrorMessage(), Result = result };
                    failed = true;
                }
                else if (action.Report) row.Report = result;
                break;
            }
        }
        return failed;
    }

    internal static void Report(Pending[] rows)
    {
        if (LocalDatabase.StoreHandler == null || !SchemaCatalog.Contains("DuplicateRecordSet")) return;
        foreach (var row in rows)
        {
            if (row.Report == null) continue;
            var ids = row.Report.getMatchResults().SelectMany(m => m.getMatchRecords()).Select(m => m.getRecord().Id).Prepend(row.Id).Distinct().ToArray();
            var set = NewRow("DuplicateRecordSet");
            set.PutInternal("RecordCount", ids.Length);
            LinkRule(set, row.Report);
            LocalDatabase.StoreHandler(set);
            foreach (var id in ids)
            {
                var item = NewRow("DuplicateRecordItem");
                item.PutInternal("DuplicateRecordSetId", set.Id);
                item.PutInternal("RecordId", id);
                LocalDatabase.StoreHandler(item);
            }
        }
    }

    private static SObject NewRow(string type)
    {
        var row = SchemaCatalog.NewSObject(type);
        var n = ++sequence;
        row.Id = ID.valueOf(SchemaCatalog.GetType(type).getKeyPrefix() + "8" + n.ToString("00000000000", CultureInfo.InvariantCulture));
        row.PutInternal("Name", (type == "DuplicateRecordSet" ? "DRS-" : "DRI-") + n.ToString("0000000000", CultureInfo.InvariantCulture));
        var now = Datetime.now();
        var user = UserInfo.getUserId();
        row.PutInternal("CreatedDate", now);
        row.PutInternal("LastModifiedDate", now);
        row.PutInternal("SystemModstamp", now);
        row.PutInternal("CreatedById", user);
        row.PutInternal("LastModifiedById", user);
        row.PutInternal("IsDeleted", false);
        return row;
    }

    // An update is checked only when it changes a field used for matching.
    private static bool Changed(Rule rule, SObject now, SObject old)
    {
        foreach (var link in rule.Links)
        {
            var match = link.Resolve();
            if (match == null) continue;
            foreach (var item in match.Items)
            {
                var field = link.Source(item.Field);
                if (!string.Equals(Text(Value(now, field)), Text(Value(old, field)), StringComparison.Ordinal)) return true;
            }
        }
        return false;
    }

    private static bool Applies(Rule rule, SObject record)
    {
        if (rule.Filter.Length == 0) return true;
        rule.Compiled ??= FormulaRuntime.CompileValidation(record.ApiName, "duplicate:" + rule.Name,
            FormulaRuntime.CriteriaFormula(record.ApiName, rule.Filter, rule.FilterLogic));
        return FormulaRuntime.ValidationFails(rule.Compiled, record, record);
    }

    // ---------- FindDuplicates ----------

    internal static List<Datacloud.FindDuplicatesResult> Find(IReadOnlyList<SObject> records)
    {
        if (records == null || records.Count == 0) throw new HandledException("The list of records to check is null or empty.");
        if (records.Count > 50) throw new HandledException("The number of records to check is greater than the permitted batch size.");
        var results = new List<Datacloud.FindDuplicatesResult>();
        var cache = new Dictionary<string, SObject[]>(StringComparer.OrdinalIgnoreCase);
        var none = new HashSet<ID>();
        foreach (var record in records)
        {
            if (record == null) throw new NullPointerException("Attempt to de-reference a null object");
            var rules = FindableFor(record.ApiName);
            if (rules.Length == 0) throw new HandledException(Wide22BDml.NoDuplicateRules(record.ApiName));
            var result = new Datacloud.FindDuplicatesResult();
            foreach (var rule in rules)
            {
                if (Applies(rule, record)) result.Results.add(Evaluate(rule, rule.Insert, record, record.Id, none, cache, true));
            }
            results.add(result);
        }
        return results;
    }

    internal static List<Datacloud.FindDuplicatesResult> FindByIds(IReadOnlyList<ID> ids)
    {
        if (ids == null) throw new NullPointerException("Attempt to de-reference a null object");
        return Find(ids.Select(id =>
        {
            if (id == null) throw new NullPointerException("Attempt to de-reference a null object");
            var stored = CorpusApiRuntime.Stored(id);
            if (stored == null || CorpusApiRuntime.IsDeleted(id)) throw new HandledException("invalid cross reference id");
            return stored;
        }).ToArray());
    }

    // ---------- Matching ----------

    private static Datacloud.DuplicateResult Evaluate(Rule rule, Action action, SObject record, ID self, HashSet<ID> skip,
        Dictionary<string, SObject[]> cache, bool asUser)
    {
        var result = new Datacloud.DuplicateResult
        {
            Rule = rule.Name,
            EntityType = record.ApiName,
            Message = rule.Message ?? DefaultMessage,
            AllowSave = !action.Block
        };
        var grant = asUser && rule.EnforceSharing ? SecurityRuntime.Current() : null;
        foreach (var link in rule.Links)
        {
            var match = link.Resolve();
            if (match == null) continue;
            var target = SecurityRuntime.Canonical(match.ObjectName);
            var matches = new Datacloud.MatchResult { EntityType = target, Rule = match.Name, Engine = match.Fuzzy ? "FuzzyMatchEngine" : "ExactMatchEngine" };
            result.Matches.add(matches);
            if (!SchemaCatalog.Contains(target)) continue;

            var input = match.Items.Select(i => Comparable(Value(record, link.Source(i.Field)), i)).ToArray();
            if (input.All(v => v == null) && !match.Items.Any(i => i.MatchBlanks)) continue;
            if (!cache.TryGetValue(target, out var candidates)) cache[target] = candidates = CorpusApiRuntime.All(target).ToArray();
            var visible = grant == null || SecurityRuntime.Can(grant, target, AccessOp.Read);
            var found = new global::System.Collections.Generic.List<Datacloud.MatchRecord>();
            foreach (var candidate in candidates)
            {
                var id = candidate.Id;
                if (id == null || id == self || skip.Contains(id)) continue;
                if (Is(target, "Lead") && Value(candidate, "IsConverted") is true) continue;
                var hit = Compare(match, input, candidate);
                if (hit == null) continue;
                matches.Found = true;
                if (!visible) continue;
                hit.Record = Project(candidate, match, grant, target);
                found.Add(hit);
            }
            foreach (var hit in found.OrderByDescending(h => h.Confidence).Take(MaxMatches)) matches.Records.add(hit);
        }
        return result;
    }

    private static Datacloud.MatchRecord Compare(MatchRule match, object[] input, SObject candidate)
    {
        var hits = new bool[input.Length];
        var diffs = new string[input.Length];
        double total = 0;
        var scored = 0;
        for (var i = 0; i < input.Length; i++)
        {
            var item = match.Items[i];
            var other = Comparable(Value(candidate, item.Field), item);
            var mine = input[i];
            double score;
            if (mine == null || other == null)
            {
                hits[i] = mine == null && other == null && item.MatchBlanks;
                score = hits[i] ? 1 : 0;
                diffs[i] = hits[i] ? "SAME" : mine == null && other == null ? "NULL" : "DIFFERENT";
            }
            else
            {
                score = Similarity(mine, other, item.Method);
                hits[i] = score >= 0.85;
                diffs[i] = score >= 1 ? "SAME" : hits[i] ? "SIMILAR" : "DIFFERENT";
            }
            if (hits[i]) { total += score; scored++; }
            else if (match.Logic == null) return null;
        }
        if (match.Logic != null && !match.Logic(hits)) return null;
        var record = new Datacloud.MatchRecord { Confidence = match.Fuzzy && scored > 0 ? M.Round(total / scored * 100) : 100 };
        for (var i = 0; i < input.Length; i++) record.Diffs.add(new Datacloud.FieldDifference { Name = match.Items[i].Field, Difference = diffs[i] });
        return record;
    }

    private static SObject Project(SObject candidate, MatchRule match, SecurityRuntime.Grant grant, string target)
    {
        var copy = SchemaCatalog.NewSObject(target);
        copy.Id = candidate.Id;
        foreach (var field in match.Items.Select(i => i.Field).Prepend("Name").Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var describe = SecurityRuntime.FieldOf(target, field);
            if (describe == null || (grant != null && !SecurityRuntime.CanField(grant, describe, AccessOp.Read))) continue;
            var value = Value(candidate, field);
            if (value != null) copy.PutInternal(describe.getName(), value);
        }
        return copy;
    }

    private static object Value(SObject record, string field)
    {
        try
        {
            var value = ApexBoxing.Unbox(FormulaRuntime.IsCalculated(record.ApiName, field) ? FormulaRuntime.Read(record, field) : record.GetStoredField(field));
            if (value == null && Is(field, "Name"))
            {
                var name = (record.GetStoredField("FirstName") + " " + record.GetStoredField("LastName")).Trim();
                return name.Length == 0 ? null : name;
            }
            return value is string s && string.IsNullOrWhiteSpace(s) ? null : value;
        }
        catch (global::System.Exception) { return null; }
    }

    private static string Text(object value) => value switch
    {
        null => null,
        ID id => id.to15(),
        decimal or double or int or long or float => Convert.ToDecimal(value, CultureInfo.InvariantCulture).ToString("0.############################", CultureInfo.InvariantCulture),
        bool b => b ? "true" : "false",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture).Trim()
    };

    // Lookups compared with fuzzy methods, such as Contact.AccountId, use the related name.
    private static object Comparable(object value, Item item)
    {
        if (value is ID id && !Is(item.Method, "Exact")) return CorpusApiRuntime.Stored(id) is { } parent ? Value(parent, "Name") : null;
        return value;
    }

    private static double Similarity(object a, object b, string method)
    {
        if (a is ID || b is ID) return Text(a) == Text(b) ? 1 : 0;
        var x = Text(a).ToLowerInvariant();
        var y = Text(b).ToLowerInvariant();
        if (Is(method, "Exact")) return x == y ? 1 : 0;
        switch (method.ToLowerInvariant())
        {
            case "phone":
                x = Digits(x); y = Digits(y);
                if (x.Length == 0 || y.Length == 0) return 0;
                return Tail(x, 10) == Tail(y, 10) ? 1 : Tail(x, 7) == Tail(y, 7) ? 0.9 : 0;
            case "zip":
                x = Regex.Replace(x, @"[^a-z0-9]", ""); y = Regex.Replace(y, @"[^a-z0-9]", "");
                if (x == y) return 1;
                return x.Length >= 5 && y.Length >= 5 && x.All(char.IsDigit) && y.All(char.IsDigit) && x[..5] == y[..5] ? 0.95 : 0;
            case "companyname":
                x = Words(x, CompanyNoise, null); y = Words(y, CompanyNoise, null);
                break;
            case "street":
                x = Words(x, null, StreetWords); y = Words(y, null, StreetWords);
                if (Regex.Match(x, @"^\d+").Value != Regex.Match(y, @"^\d+").Value) return 0;
                break;
            case "firstname":
                x = Words(x, null, Nicknames); y = Words(y, null, Nicknames);
                if (x.Length == 1 || y.Length == 1) return x == y ? 1 : x.Length > 0 && y.Length > 0 && x[0] == y[0] ? 0.85 : 0;
                break;
            case "title":
                x = Words(x, null, TitleWords); y = Words(y, null, TitleWords);
                break;
            default:
                x = Words(x, null, null); y = Words(y, null, null);
                break;
        }
        if (x == y) return 1;
        if (x.Length == 0 || y.Length == 0) return 0;
        var score = JaroWinkler(x, y);
        if (score < 0.85 && Soundex(x) == Soundex(y) && score > 0.75) score = 0.85;
        return M.Min(score, 0.99);
    }

    private static string Digits(string s) => new(s.Where(char.IsDigit).ToArray());
    private static string Tail(string s, int n) => s.Length > n ? s[^n..] : s;

    private static readonly HashSet<string> CompanyNoise = new() { "the", "inc", "incorporated", "corp", "corporation", "co", "company", "llc", "ltd", "limited", "gmbh", "plc" };
    private static readonly Dictionary<string, string> StreetWords = new() { ["street"] = "st", ["avenue"] = "ave", ["road"] = "rd", ["boulevard"] = "blvd", ["drive"] = "dr", ["lane"] = "ln", ["court"] = "ct", ["north"] = "n", ["south"] = "s", ["east"] = "e", ["west"] = "w", ["suite"] = "ste" };
    private static readonly Dictionary<string, string> TitleWords = new() { ["vp"] = "vice president", ["mgr"] = "manager", ["dir"] = "director", ["sr"] = "senior", ["jr"] = "junior", ["ceo"] = "chief executive officer", ["exec"] = "executive" };
    private static readonly Dictionary<string, string> Nicknames = new() { ["bob"] = "robert", ["rob"] = "robert", ["bill"] = "william", ["will"] = "william", ["jim"] = "james", ["mike"] = "michael", ["tom"] = "thomas", ["dick"] = "richard", ["rick"] = "richard", ["liz"] = "elizabeth", ["beth"] = "elizabeth", ["kate"] = "katherine", ["kathy"] = "katherine", ["joe"] = "joseph", ["dave"] = "david", ["dan"] = "daniel", ["chris"] = "christopher", ["steve"] = "steven", ["stephen"] = "steven", ["tony"] = "anthony" };

    private static string Words(string s, HashSet<string> drop, Dictionary<string, string> swap)
    {
        var plain = new StringBuilder();
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            plain.Append(char.IsLetterOrDigit(c) ? c : c == '\'' ? '\0' : ' ');
        }
        var words = plain.ToString().Replace("\0", "").Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var kept = words.Where(w => drop == null || !drop.Contains(w)).Select(w => swap != null && swap.TryGetValue(w, out var v) ? v : w).ToArray();
        return string.Join(" ", kept.Length == 0 ? words : kept);
    }

    private static string Soundex(string s)
    {
        const string codes = "01230120022455012623010202";
        var letters = s.Where(c => c is >= 'a' and <= 'z').ToArray();
        if (letters.Length == 0) return s;
        var sb = new StringBuilder().Append(letters[0]);
        var last = codes[letters[0] - 'a'];
        foreach (var c in letters.Skip(1))
        {
            var code = codes[c - 'a'];
            if (code != '0' && code != last) sb.Append(code);
            if (c is not ('h' or 'w')) last = code;
            if (sb.Length == 4) break;
        }
        return sb.ToString().PadRight(4, '0');
    }

    private static double JaroWinkler(string a, string b)
    {
        var range = M.Max(0, M.Max(a.Length, b.Length) / 2 - 1);
        var ma = new bool[a.Length];
        var mb = new bool[b.Length];
        double m = 0;
        for (var i = 0; i < a.Length; i++)
            for (var j = M.Max(0, i - range); j < M.Min(b.Length, i + range + 1); j++)
                if (!mb[j] && a[i] == b[j]) { ma[i] = mb[j] = true; m++; break; }
        if (m == 0) return 0;
        double t = 0;
        for (int i = 0, k = 0; i < a.Length; i++)
        {
            if (!ma[i]) continue;
            while (!mb[k]) k++;
            if (a[i] != b[k++]) t++;
        }
        var jaro = (m / a.Length + m / b.Length + (m - t / 2) / m) / 3;
        var prefix = 0;
        while (prefix < M.Min(4, M.Min(a.Length, b.Length)) && a[prefix] == b[prefix]) prefix++;
        return jaro + prefix * 0.1 * (1 - jaro);
    }

    // ---------- Standard matching rules ----------

    private static MatchRule Standard(string type, string name)
    {
        if (name == null || !name.StartsWith("Standard_", StringComparison.OrdinalIgnoreCase)) return null;
        MatchRule rule;
        if (Is(type, "Account") && name.Contains("Account_Match", StringComparison.OrdinalIgnoreCase) && !name.Contains("Person", StringComparison.OrdinalIgnoreCase))
            rule = Build(type, name, "(1 AND 2) OR (1 AND 3) OR (1 AND 4) OR (1 AND 5) OR (1 AND 6) OR (2 AND 3) OR (2 AND 4)",
                "Name:CompanyName", "BillingStreet:Street", "BillingCity:City", "BillingPostalCode:Zip", "Phone:Phone", "Website:Exact");
        else if (Is(type, "Contact")) rule = Person(type, name, "AccountId", "Mailing");
        else if (Is(type, "Lead")) rule = Person(type, name, "Company", "");
        else if (Is(type, "Individual"))
            rule = Build(type, name, "1 AND 2", "FirstName:FirstName", "LastName:LastName");
        else return null;
        return rule;
    }

    private static MatchRule Person(string type, string name, string company, string address) =>
        Build(type, name, "(1 AND 2 AND 4) OR (1 AND 3) OR (1 AND 2 AND 5) OR (1 AND 2 AND 6) OR (1 AND 2 AND 4 AND 3) OR (1 AND 2 AND 4 AND 5)",
            "FirstName:FirstName", "LastName:LastName", "Email:Exact", company + ":CompanyName", "Phone:Phone", address + "Street:Street", address + "City:City", address + "PostalCode:Zip");

    private static MatchRule Build(string type, string name, string logic, params string[] items) => new()
    {
        ObjectName = type,
        Name = name,
        Active = true,
        Items = items.Select(i => i.Split(':')).Select(p => new Item { Field = p[0], Method = p[1] }).ToArray(),
        Logic = Logic.Parse(logic, items.Length)
    };

    // ---------- Definitions ----------

    private sealed class Rule
    {
        public string ObjectName, Name, Label, Message, FilterLogic;
        public bool Active, EnforceSharing;
        public int Order;
        public Action Insert, Update;
        public Link[] Links = Array.Empty<Link>();
        public (string, string, string)[] Filter;
        public FormulaDefinition Compiled;
    }

    private sealed class Action
    {
        public bool Block, Alert, Report;
        public static Action Of(XElement root, string when)
        {
            var ops = Children(root, "operationsOn" + when).Select(e => e.Value.Trim()).ToArray();
            return new Action { Block = Is(Read(root, "actionOn" + when), "Block"), Alert = ops.Any(o => Is(o, "Alert")), Report = ops.Any(o => Is(o, "Report")) };
        }
    }

    private sealed class Link
    {
        public string ObjectName, Name;
        public readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase);
        private MatchRule standard;
        public string Source(string field) => Map.TryGetValue(field, out var source) ? source : field;
        public MatchRule Resolve()
        {
            if (MatchRules.TryGetValue(ObjectName + "." + Name, out var rule) && rule.Items.Length > 0) return rule.Active ? rule : null;
            return standard ??= Standard(ObjectName, Name);
        }
    }

    private sealed class MatchRule
    {
        public string ObjectName, Name;
        public bool Active;
        public Item[] Items;
        public Func<bool[], bool> Logic;
        public bool Fuzzy => Items.Any(i => !Is(i.Method, "Exact"));
    }

    private sealed class Item
    {
        public string Field, Method;
        public bool MatchBlanks;
    }

    private sealed class Logic
    {
        private string[] tokens;
        private int at, count;

        public static Func<bool[], bool> Parse(string text, int count)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var parser = new Logic { tokens = Regex.Matches(text.ToUpperInvariant(), @"\d+|AND|OR|NOT|[()]").Select(m => m.Value).ToArray(), count = count };
            try
            {
                var result = parser.Or();
                return parser.at == parser.tokens.Length ? result : null;
            }
            catch (FormatException) { return null; }
        }

        private string Next => at < tokens.Length ? tokens[at] : null;

        private Func<bool[], bool> Or()
        {
            var left = And();
            while (Next == "OR") { at++; var l = left; var r = And(); left = v => l(v) || r(v); }
            return left;
        }

        private Func<bool[], bool> And()
        {
            var left = Term();
            while (Next == "AND") { at++; var l = left; var r = Term(); left = v => l(v) && r(v); }
            return left;
        }

        private Func<bool[], bool> Term()
        {
            var token = Next ?? throw new FormatException();
            at++;
            if (token == "NOT") { var inner = Term(); return v => !inner(v); }
            if (token == "(")
            {
                var inner = Or();
                if (Next != ")") throw new FormatException();
                at++;
                return inner;
            }
            if (!int.TryParse(token, out var n) || n < 1 || n > count) throw new FormatException();
            return v => v[n - 1];
        }
    }

    private static IEnumerable<XElement> Children(XElement parent, string name) =>
        parent?.Elements().Where(e => e.Name.LocalName == name) ?? Enumerable.Empty<XElement>();
    private static XElement Child(XElement parent, string name) => Children(parent, name).FirstOrDefault();
    private static string Read(XElement parent, string name)
    {
        var value = Child(parent, name)?.Value.Trim();
        return string.IsNullOrEmpty(value) ? null : value;
    }
}

public static partial class Database
{
    public class DuplicateError : Error
    {
        internal Datacloud.DuplicateResult Result;
        public Datacloud.DuplicateResult getDuplicateResult() => Result;
    }
}

public static class Datacloud
{
    public static class FindDuplicates
    {
        public static List<FindDuplicatesResult> findDuplicates(List<SObject> sObjects) => DuplicateRuleRuntime.Find(sObjects);
    }

    public static class FindDuplicatesByIds
    {
        public static List<FindDuplicatesResult> findDuplicatesByIds(List<ID> ids) => DuplicateRuleRuntime.FindByIds(ids);
    }

    public class FindDuplicatesResult
    {
        internal readonly List<DuplicateResult> Results = new();
        public List<DuplicateResult> getDuplicateResults() => new(Results);
        public List<Database.Error> getErrors() => new();
        public bool isSuccess() => true;
    }

    public class DuplicateResult
    {
        internal string Rule, EntityType, Message;
        internal bool AllowSave;
        internal readonly List<MatchResult> Matches = new();
        internal bool HasMatches => Matches.Any(m => m.Found);
        public string getDuplicateRule() => Rule;
        public string getDuplicateRuleEntityType() => EntityType;
        public string getErrorMessage() => Message;
        public List<MatchResult> getMatchResults() => new(Matches);
        public bool isAllowSave() => AllowSave;
    }

    public class MatchResult
    {
        internal string EntityType, Engine, Rule;
        internal bool Found;
        internal readonly List<MatchRecord> Records = new();
        public string getEntityType() => EntityType;
        public List<Database.Error> getErrors() => new();
        public string getMatchEngine() => Engine;
        public List<MatchRecord> getMatchRecords() => new(Records);
        public string getRule() => Rule;
        public int getSize() => Records.Count;
        public bool isSuccess() => true;
    }

    public class MatchRecord
    {
        internal double Confidence;
        internal SObject Record;
        internal readonly List<FieldDifference> Diffs = new();
        public List<AdditionalInformationMap> getAdditionalInformation() => new();
        public List<FieldDifference> getFieldDiffs() => new(Diffs);
        public double getMatchConfidence() => Confidence;
        public SObject getRecord() => Record;
    }

    public class AdditionalInformationMap
    {
        public string getName() => null;
        public string getValue() => null;
    }

    public class FieldDifference
    {
        internal string Difference, Name;
        public string getDifference() => Difference;
        public string getName() => Name;
    }
}
