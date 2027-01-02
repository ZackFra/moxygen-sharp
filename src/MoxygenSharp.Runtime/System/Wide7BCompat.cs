using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apex.System;

public static partial class Wide7BCompat
{
    // The engine asks for an object type by name; an Apex class of the same name is not it.
    public static Type RecordType(string name)
    {
        var type = Type.forName(name);
        if (type?.clr() is not { } clr || typeof(SObject).IsAssignableFrom(clr) || !SchemaCatalog.Contains(name)) return type;
        var record = SchemaCatalog.NewSObject(name);
        return new Type(record.GetType(), record.ApiName);
    }

    // ---------- Lookup filters ----------

    private sealed record Criterion(string Field, string Operation, string Value, string ValueField);
    private sealed record LookupFilter(string Field, string Message, Criterion[] Items, Func<bool[], bool> Logic);
    private static readonly Dictionary<string, global::System.Collections.Generic.List<LookupFilter>> Filters = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Operations = new(StringComparer.OrdinalIgnoreCase)
    {
        "equals", "notEqual", "lessThan", "greaterThan", "lessOrEqual", "greaterOrEqual", "contains", "notContain", "startsWith", "includes", "excludes"
    };

    public static void RegisterLookupFilter(string owner, string field, string xml)
    {
        var root = XElement.Parse(xml);
        var ns = root.Name.Namespace;
        string Read(XElement e, string n) => e.Element(ns + n)?.Value.Trim();
        if (!SoqlCompat.Same(Read(root, "active"), "true") || SoqlCompat.Same(Read(root, "isOptional"), "true")) return;
        var items = root.Elements(ns + "filterItems").Select(i => new Criterion(Read(i, "field"), Read(i, "operation"), Read(i, "value") ?? "", Read(i, "valueField"))).ToArray();
        if (items.Length == 0 || items.Any(i => string.IsNullOrEmpty(i.Field) || i.Operation == null || !Operations.Contains(i.Operation))) return;
        var text = Read(root, "booleanFilter");
        var logic = DuplicateRuleRuntime.FilterLogic(text, items.Length);
        if (logic == null && !string.IsNullOrEmpty(text)) return;
        var message = Read(root, "errorMessage");
        owner = ProjectNamespace.Local(owner);
        field = ProjectNamespace.Local(field);
        if (!Filters.TryGetValue(owner, out var list)) Filters[owner] = list = new();
        list.RemoveAll(f => SoqlCompat.Same(f.Field, field));
        list.Add(new LookupFilter(field, string.IsNullOrEmpty(message) ? "Value does not exist or does not match filter criteria." : message, items, logic));
    }

    internal static bool HasFilters(SObject record) => Filters.Count > 0 && record?.ApiName != null && Filters.ContainsKey(record.ApiName);

    // Required filters are checked on every save, also when the lookup itself is unchanged.
    internal static List<Database.Error> CheckFilters(SObject record, SObject prior)
    {
        if (!HasFilters(record) || (prior == null && record.Id != null)) return null;
        List<Database.Error> errors = null;
        SObject current = null;
        foreach (var filter in Filters[record.ApiName])
        {
            var value = record.isSet(filter.Field) || prior == null ? record.GetStoredField(filter.Field) : prior.GetStoredField(filter.Field);
            if (DataCompatRuntime.AsId(value) is not { } id || CorpusApiRuntime.Stored(id) is not { } target) continue;
            if (current == null)
            {
                current = prior == null ? SchemaCatalog.NewSObject(record.ApiName) : prior.CopyRecord();
                foreach (var pair in record.getPopulatedFieldsAsMap()) current.PutInternal(pair.Key, pair.Value);
                if (prior == null)
                {
                    if (current.GetStoredField("RecordTypeId") == null && RecordTypeCatalog.InsertDefaultId(record.ApiName) is { } type) current.PutInternal("RecordTypeId", type);
                    if (current.GetStoredField("OwnerId") == null && SoqlCompat.Field(record.ApiName, "OwnerId") != null) current.PutInternal("OwnerId", UserInfo.getUserId());
                    RecordTypeCatalog.MarkPersonAccount(current);
                }
            }

            var hits = new bool[filter.Items.Length];
            var known = true;
            for (var i = 0; i < hits.Length && known; i++)
            {
                if (Test(filter.Items[i], current, target) is { } hit) hits[i] = hit;
                else known = false;
            }
            if (!known || (filter.Logic?.Invoke(hits) ?? hits.All(h => h))) continue;
            var error = new Database.Error { statusCode = StatusCode.FIELD_FILTER_VALIDATION_EXCEPTION, message = filter.Message };
            error.AddField(filter.Field);
            (errors ??= new List<Database.Error>()).add(error);
        }
        return errors;
    }

    private readonly record struct Operand(object Value, DescribeFieldResult Field, RecordTypeDef Type, bool IsType);

    // Null when the criterion cannot be evaluated here.
    private static bool? Test(Criterion c, SObject source, SObject target)
    {
        if (Resolve(c.Field, source, target) is not { } left) return null;
        var op = c.Operation.ToLowerInvariant();
        var negate = op is "notequal" or "notcontain" or "excludes";
        if (!string.IsNullOrEmpty(c.ValueField))
        {
            if (Resolve(c.ValueField, source, target) is not { } right) return null;
            if (left.Value == null || right.Value == null)
                return op is "equals" or "notequal" ? (left.Value == null && right.Value == null) != negate : negate;
            return Compare(left.Value, right.Value, op);
        }

        var wanted = c.Value.Length == 0 ? new[] { "" } : c.Value.Split(',').Select(v => v.Trim().Trim('"')).ToArray();
        var type = left.Field?.getType();
        if (left.IsType)
        {
            if (op is not ("equals" or "notequal")) return null;
            var hit = wanted.Any(w => left.Type == null ? w.Length == 0 || SoqlCompat.Same(w, "Master")
                : w == left.Type.Label || w == left.Type.DeveloperName || w == left.Type.ObjectName + "." + left.Type.DeveloperName || w == left.Type.Id?.ToString());
            return hit != negate;
        }
        if (type == DisplayType.BOOLEAN)
        {
            if (op is not ("equals" or "notequal")) return null;
            var on = left.Value is true || SoqlCompat.Same(left.Value as string, "true");
            return (on == (SoqlCompat.Same(wanted[0], "true") || wanted[0] == "1")) != negate;
        }
        if (left.Value == null)
        {
            if (op is "equals" or "notequal") return wanted.Contains("") != negate;
            return negate;
        }
        if (type is DisplayType.REFERENCE or DisplayType.ID && wanted[0].Length > 0 && wanted[0].Length is not (15 or 18))
        {
            // A literal compared with a lookup names the related record.
            if (op is not ("equals" or "notequal") || SoqlCompat.Stored(left.Value) is not { } related) return null;
            left = left with { Value = related.GetStoredField("Name"), Field = null };
            if (left.Value == null) return null;
        }

        var any = false;
        foreach (var w in wanted)
        {
            if (w.Length == 0) continue;
            object right = w;
            if (SoqlCompat.IsNumber(left.Value))
            {
                if (!decimal.TryParse(w, NumberStyles.Number, CultureInfo.InvariantCulture, out var n)) return null;
                right = n;
            }
            else if (left.Value is Date or Datetime or Time) return null;
            else if (left.Value is ID && DataCompatRuntime.AsId(w) is { } id) right = id;
            else if (type is DisplayType.PICKLIST or DisplayType.MULTIPICKLIST && left.Field != null)
                right = left.Field.getPicklistValues().FirstOrDefault(p => p.getLabel() == w && p.getValue() != w)?.getValue() ?? w;
            if (Compare(left.Value, right, op) is not { } one) return null;
            if (one != negate) { any = true; break; }
        }
        return any != negate;
    }

    private static bool? Compare(object a, object b, string op)
    {
        var x = Convert.ToString(a, CultureInfo.InvariantCulture);
        var y = Convert.ToString(b, CultureInfo.InvariantCulture);
        var order = SoqlCompat.IsNumber(a) && SoqlCompat.IsNumber(b) || a is ID || b is ID || a is Date or Datetime ? SoqlCompat.Compare(a, b) : string.CompareOrdinal(x, y);
        return op switch
        {
            "equals" => order == 0,
            "notequal" => order != 0,
            "lessthan" => order < 0,
            "greaterthan" => order > 0,
            "lessorequal" => order <= 0,
            "greaterorequal" => order >= 0,
            "contains" => x.Contains(y, StringComparison.Ordinal),
            "notcontain" => !x.Contains(y, StringComparison.Ordinal),
            "startswith" => x.StartsWith(y, StringComparison.Ordinal),
            "includes" => x.Split(';').Contains(y),
            "excludes" => !x.Split(';').Contains(y),
            _ => null
        };
    }

    private static Operand? Resolve(string path, SObject source, SObject target)
    {
        var parts = path.Split('.').Select(ProjectNamespace.Local).ToArray();
        if (parts.Length < 2) return null;
        SObject at;
        string owner;
        if (SoqlCompat.Same(parts[0], "$Source")) at = source;
        else if (SoqlCompat.Same(parts[0], "$User")) at = CorpusApiRuntime.Stored(UserInfo.getUserId());
        else if (SoqlCompat.Same(parts[0], target.ApiName)) at = target;
        else return null;
        if (at == null) return null;
        owner = at.ApiName;

        for (var i = 1; i < parts.Length - 1; i++)
        {
            if (SoqlCompat.Same(parts[i], "RecordType"))
            {
                if (i != parts.Length - 2 || !RecordTypeCatalog.HasCustomTypes(owner)) return null;
                var def = TypeOf(at);
                var last = parts[^1].ToLowerInvariant();
                if (last is not ("name" or "developername" or "id")) return null;
                return new Operand(def == null ? null : last == "name" ? def.Label : last == "id" ? def.Id : def.DeveloperName, null, null, false);
            }
            var rel = (parts[i].EndsWith("__r", StringComparison.OrdinalIgnoreCase) ? SoqlCompat.Field(owner, parts[i][..^1] + "c") : SoqlCompat.Relationship(owner, parts[i])) ?? SoqlCompat.Field(owner, parts[i] + "Id");
            var refs = rel?.getReferenceTo();
            if (refs == null || refs.Count == 0) return null;
            var next = at == null ? null : DataCompatRuntime.AsId(at.GetStoredField(rel.getName()));
            at = next == null ? null : CorpusApiRuntime.Stored(next);
            if (next != null && at == null) return null;
            owner = at?.ApiName ?? refs[0].ToString();
        }

        var name = parts[^1];
        if (SoqlCompat.Same(name, "RecordTypeId"))
        {
            if (!RecordTypeCatalog.HasCustomTypes(owner)) return null;
            var def = TypeOf(at);
            return new Operand(def?.Id, null, def, true);
        }
        if (SoqlCompat.Same(name, "Id")) return new Operand(at?.Id, null, null, false);
        var field = SoqlCompat.Field(owner, name);
        if (field == null) return null;
        if (at == null) return new Operand(null, field, null, false);
        object value;
        try { value = ApexBoxing.Unbox(FormulaRuntime.IsCalculated(owner, field.getName()) ? FormulaRuntime.Read(at, field.getName()) : at.GetStoredField(field.getName())); }
        catch (global::System.Exception) { return null; }
        if (value == null && ReferenceEquals(at, source) && source.Id == null) value = field.getDefaultValue();
        // Standard values the local store leaves unset are unknown, not blank.
        if (value == null && !field.isCustom() && field.getType() != DisplayType.BOOLEAN && !ReferenceEquals(at, source) && owner == "User") return null;
        if (value is string s && s.Length == 0) value = null;
        return new Operand(value, field, null, false);
    }

    private static RecordTypeDef TypeOf(SObject record)
    {
        var id = record?.GetStoredField("RecordTypeId")?.ToString();
        var def = id == null ? null : RecordTypeCatalog.Find(record.ApiName, id);
        return def == null || def.Master ? null : def;
    }

    // ---------- Dynamic SOQL ----------

    private static readonly Regex Plain = new(@"^[A-Za-z]\w*$", RegexOptions.Compiled);
    private static readonly Regex Condition = new(@"(?<![\w.:$])([A-Za-z]\w*)\s*(?:!=|<>|<=|>=|=|<|>|\bNOT\s+(?:IN|LIKE)\b|\b(?:IN|LIKE|INCLUDES|EXCLUDES)\b)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Call = new(@"^[A-Za-z_][\w]*\s*\(\s*([A-Za-z]\w*)\s*\)(?:\s+[A-Za-z]\w*)?$", RegexOptions.Compiled);
    private static readonly Regex Aliased = new(@"^([A-Za-z]\w*)(?:\s+[A-Za-z]\w*)?$", RegexOptions.Compiled);
    private static readonly Regex Ordered = new(@"^([A-Za-z]\w*)(?:\s+(?:ASC|DESC))?(?:\s+NULLS\s+(?:FIRST|LAST))?$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex Inner = new(@"\(\s*SELECT\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly HashSet<string> Keywords = new(StringComparer.OrdinalIgnoreCase) { "AND", "OR", "NOT", "WHERE", "NULL", "TRUE", "FALSE" };
    private static readonly HashSet<string> Common = new(("Id Name IsDeleted OwnerId RecordTypeId CreatedDate CreatedById LastModifiedDate LastModifiedById SystemModstamp " +
        "LastActivityDate LastViewedDate LastReferencedDate CurrencyIsoCode SetupOwnerId ConnectionReceivedId ConnectionSentId MayEdit IsLocked UserRecordAccessId " +
        "Division IsPartner IsCustomerPortal PersonIndividualId IndividualId MiddleName Suffix InformalName Salutation IsPriorityRecord").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> Objects = new(("Name AggregateResult Activity LookedUpFromActivity OwnedContentDocument").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly bool Lenient = Environment.GetEnvironmentVariable("MOXYGEN_LENIENT_SOQL") == "1";
    private static readonly global::System.Collections.Concurrent.ConcurrentDictionary<string, bool> Valid = new();

    private static readonly HashSet<string> Phantoms = new(StringComparer.OrdinalIgnoreCase);
    public static void MarkPhantom(string name) => Phantoms.Add(name);

    // Rejects objects and columns that dynamic SOQL names but that cannot exist.
    internal static void CheckQuery(string soql)
    {
        if (Lenient || string.IsNullOrWhiteSpace(soql) || LocalDatabase.QueryHandler == null || Valid.ContainsKey(soql)) return;
        var shape = SoqlCompat.Parse(ProjectNamespace.LocalQuery(soql));
        if (shape == null || !Plain.IsMatch(shape.From)) return;
        if (!SchemaCatalog.Contains(shape.From) || Phantoms.Count > 0 && Phantoms.Contains(shape.From))
        {
            if (UnknownObject(shape.From))
                throw new QueryException($"sObject type '{shape.From}' is not supported. If you are attempting to use a custom object, be sure to append the '__c' after the entity name. Please reference your WSDL or the describe call for the appropriate names.");
            return;
        }
        var describe = SchemaCatalog.GetType(shape.From).getDescribe();
        var target = describe.getName();
        var custom = target.EndsWith("__c", StringComparison.OrdinalIgnoreCase);
        CheckFileName(target, shape.Select);
        if (custom ? ObjectMetadata.For(target) == null || ProjectNamespace.Prefix != null : OrgACompat.Object(target) == null) return;
        var fields = describe.fields.getMap();

        void Check(string name)
        {
            if (!custom) CheckName(target, name);
            if (fields.ContainsKey(name) || Common.Contains(name) || Keywords.Contains(name)) return;
            if (name.Contains("__"))
            {
                // Namespaced, person-account and compound parts may come from elsewhere.
                if (!name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || name.IndexOf("__", StringComparison.Ordinal) != name.Length - 3) return;
                if (fields.ContainsKey(name[..^3] + "Latitude__s") || fields.ContainsKey(name[..^3] + "Street__s")) return;
            }
            else if (!custom && (StandardCatalog.Get(target)?.Find(name) != null || OrgACompat.Find(target, name) != null || StandardFieldDescribe.Find(target, name) != null)) return;
            if (CorpusApiRuntime.All(target).Take(50).Any(r => r.isSet(name))) return;
            throw new QueryException($"No such column '{name}' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.");
        }

        var grouped = shape.Has("GROUP BY");
        foreach (var item in SoqlCompat.Split(shape.Select))
        {
            if (Plain.IsMatch(item)) Check(item);
            else if (grouped && Aliased.Match(item) is { Success: true } a) Check(a.Groups[1].Value);
            else if (Call.Match(item) is { Success: true } c && !item.StartsWith("FIELDS", StringComparison.OrdinalIgnoreCase)) Check(c.Groups[1].Value);
        }
        if (shape.Get("WHERE") is { } where)
        {
            Wide8CCompat.CheckIdLiterals(target, where);
            var masked = DataCompatRuntime.Mask(where);
            for (var m = Inner.Match(masked); m.Success; m = Inner.Match(masked))
            {
                var end = SoqlCompat.Close(masked, m.Index);
                if (end < 0) { masked = masked.Substring(0, m.Index); break; }
                masked = masked.Substring(0, m.Index) + new string(' ', end - m.Index + 1) + masked.Substring(end + 1);
            }
            masked = Regex.Replace(masked, @":\s*[\w.]+(\(\))?", " 0 ");
            foreach (Match m in Condition.Matches(masked)) Check(m.Groups[1].Value);
        }
        if (grouped)
            foreach (var item in SoqlCompat.Split(shape.Get("GROUP BY"))) if (Plain.IsMatch(item)) Check(item);
        if (!grouped && shape.Get("ORDER BY") is { } order)
            foreach (var item in SoqlCompat.Split(order)) if (Ordered.Match(item) is { Success: true } o) Check(o.Groups[1].Value);

        CheckRelations(target, shape);
        CheckRelatedColumns(target, shape, false);
        if (Valid.Count > 5000) Valid.Clear();
        Valid.TryAdd(soql, true);
    }

    private static bool UnknownObject(string name)
    {
        if (Objects.Contains(name) || StandardCatalog.Contains(name)) return false;
        if (name.Contains("__"))
        {
            if (!name.EndsWith("__c", StringComparison.OrdinalIgnoreCase) || name.IndexOf("__", StringComparison.Ordinal) != name.Length - 3) return false;
        }
        else if (StandardCatalog.Count == 0) return false;
        return !CorpusApiRuntime.All(name).Any();
    }
}

public static partial class DuplicateRuleRuntime
{
    internal static Func<bool[], bool> FilterLogic(string text, int count) => Logic.Parse(text, count);

    private static readonly bool EnforceStandard = Environment.GetEnvironmentVariable("MOXYGEN_STANDARD_DUPLICATE_RULES") is "1" or "true";

    private static readonly Rule[] StandardRules =
    {
        Builtin("Account", "Standard_Account_Duplicate_Rule", "Standard Account Duplicate Rule", "Account", "Standard_Account_Match_Rule_v1_0", true),
        Builtin("Contact", "Standard_Contact_Duplicate_Rule", "Standard Contact Duplicate Rule", "Contact", "Standard_Contact_Match_Rule_v1_1", true),
        Builtin("Lead", "Standard_Lead_Duplicate_Rule", "Standard Lead Duplicate Rule", "Lead", "Standard_Lead_Match_Rule_v1_0", true),
        Builtin("Contact", "Standard_Rule_for_Contacts_with_Duplicate_Leads", "Standard Rule for Contacts with Duplicate Leads", "Lead", "Standard_Lead_Match_Rule_v1_0", false),
        Builtin("Lead", "Standard_Rule_for_Leads_with_Duplicate_Contacts", "Standard Rule for Leads with Duplicate Contacts", "Contact", "Standard_Contact_Match_Rule_v1_1", false),
    };

    private static Rule Builtin(string type, string name, string label, string other, string match, bool active) => new()
    {
        ObjectName = type, Name = name, Label = label, Active = active, EnforceSharing = true, Order = int.MaxValue,
        Insert = new Action { Alert = true, Report = true }, Update = new Action { Report = true },
        Links = new[] { new Link { ObjectName = other, Name = match } }, Filter = Array.Empty<(string, string, string)>()
    };

    private static IEnumerable<Rule> Defaults => StandardRules.Where(s => !Rules.Any(r => Is(r.ObjectName, s.ObjectName) && Is(r.Name, s.Name)));

    // Projects that define their own rules for an object decide what applies to it.
    private static Rule[] FindableFor(string type)
    {
        var rules = ActiveFor(type);
        return rules.Length > 0 || Rules.Any(r => Is(r.ObjectName, type)) ? rules : StandardRules.Where(r => r.Active && Is(r.ObjectName, type)).ToArray();
    }

    // Built-in rules stay out of DML unless asked for: most test data repeats the same names.
    private static bool StandardOnDml(SObject r) =>
        r?.ApiName is "Account" or "Contact" or "Lead" && (EnforceStandard || r.getOptions()?.duplicateRuleHeader?.allowSave == true);

    private static Rule[] EnforcedFor(SObject r) => StandardOnDml(r) ? FindableFor(r.ApiName) : ActiveFor(r.ApiName);

    private static ID RuleId(string prefix, string type, string name)
    {
        const string digits = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes((type + "." + name).ToLowerInvariant()));
        return ID.valueOf(prefix + new string(hash.Take(12).Select(b => digits[b % 62]).ToArray()));
    }

    private static ID RuleId(Rule r) => RuleId("0Bm", r.ObjectName, r.Name);

    private static void Stamp(SObject row)
    {
        var now = Datetime.now();
        var user = UserInfo.getUserId();
        row.PutInternal("CreatedDate", now);
        row.PutInternal("LastModifiedDate", now);
        row.PutInternal("SystemModstamp", now);
        row.PutInternal("CreatedById", user);
        row.PutInternal("LastModifiedById", user);
        row.PutInternal("IsDeleted", false);
    }

    private static void Seed(string type, ID id, params (string, object)[] values)
    {
        if (CorpusApiRuntime.Stored(id) != null) return;
        var row = SchemaCatalog.NewSObject(type);
        row.Id = id;
        Stamp(row);
        foreach (var (f, v) in values) if (v != null) row.PutInternal(f, v);
        LocalDatabase.StoreHandler(row);
    }

    internal static void Prepare(string soql)
    {
        if (soql.IndexOf("DuplicateR", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            SchemaCatalog.ExtendFromCatalog("DuplicateRecordSet", "DuplicateRuleId");
            foreach (var r in Rules.Concat(Defaults))
                Seed("DuplicateRule", RuleId(r), ("DeveloperName", r.Name), ("MasterLabel", r.Label ?? r.Name), ("SobjectType", r.ObjectName), ("IsActive", r.Active));
        }
        if (soql.IndexOf("MatchingRule", StringComparison.OrdinalIgnoreCase) >= 0 && SchemaCatalog.Contains("MatchingRule"))
        {
            foreach (var m in MatchRules.Values)
                Seed("MatchingRule", RuleId("0JD", m.ObjectName, m.Name), ("DeveloperName", m.Name), ("MasterLabel", m.Name), ("SobjectType", m.ObjectName),
                    ("RuleStatus", m.Active ? "Active" : "Inactive"), ("MatchEngine", m.Fuzzy ? "FuzzyMatchEngine" : "ExactMatchEngine"));
            foreach (var (type, name, label) in new[] { ("Account", "Standard_Account_Match_Rule_v1_0", "Standard Account Matching Rule v1.0"),
                ("Contact", "Standard_Contact_Match_Rule_v1_1", "Standard Contact Matching Rule v1.1"), ("Lead", "Standard_Lead_Match_Rule_v1_0", "Standard Lead Matching Rule v1.0") })
                Seed("MatchingRule", RuleId("0JD", type, name), ("DeveloperName", name), ("MasterLabel", label), ("SobjectType", type), ("RuleStatus", "Active"), ("MatchEngine", "FuzzyMatchEngine"));
        }
    }

    private static void LinkRule(SObject set, Datacloud.DuplicateResult result)
    {
        var rule = Rules.Concat(Defaults).FirstOrDefault(r => Is(r.ObjectName, result.EntityType) && Is(r.Name, result.Rule));
        if (rule == null) return;
        Prepare("DuplicateRule");
        set.PutInternal("DuplicateRuleId", RuleId(rule));
    }

    // ---------- Duplicate record sets ----------

    internal static bool IsSetData(SObject r) => r?.ApiName is "DuplicateRecordSet" or "DuplicateRecordItem";

    internal static Database.Error CheckSetData(SObject r, bool inserting)
    {
        if (!inserting || !IsSetData(r)) return null;
        if (r.ApiName == "DuplicateRecordSet")
            return r.GetStoredField("DuplicateRuleId") == null ? new Database.Error { statusCode = StatusCode.REQUIRED_FIELD_MISSING, message = "Specify a value for the Duplicate Rule ID field." } : null;
        if (DataCompatRuntime.AsId(r.GetStoredField("RecordId")) is not { } record)
        {
            var missing = new Database.Error { statusCode = StatusCode.REQUIRED_FIELD_MISSING, message = "Required fields are missing: [RecordId]" };
            missing.AddField("RecordId");
            return missing;
        }
        var set = DataCompatRuntime.AsId(r.GetStoredField("DuplicateRecordSetId"));
        var same = ItemsOf(set).FirstOrDefault(i => DataCompatRuntime.AsId(i.GetStoredField("RecordId")) == record);
        return same == null ? null : new Database.Error { statusCode = StatusCode.DUPLICATE_VALUE, message = "duplicate value found: RecordId duplicates value on record with id: " + same.Id };
    }

    internal static Database.Error CheckBatch(SObject r, List<SObject> batch, int index)
    {
        if (index == 0 || r.ApiName != "DuplicateRecordItem") return StandardRecordDefaults.CheckPermissionBatch(r, batch, index) ?? StandardRecordDefaults.CheckStandardPrice(r, batch);
        var set = DataCompatRuntime.AsId(r.GetStoredField("DuplicateRecordSetId"));
        var record = DataCompatRuntime.AsId(r.GetStoredField("RecordId"));
        for (var i = 0; i < index; i++)
            if (batch[i] is { ApiName: "DuplicateRecordItem" } o && DataCompatRuntime.AsId(o.GetStoredField("DuplicateRecordSetId")) == set && DataCompatRuntime.AsId(o.GetStoredField("RecordId")) == record)
                return new Database.Error { statusCode = StatusCode.DUPLICATE_VALUE, message = "duplicate value found: RecordId duplicates value on record with id: <unknown>" };
        return null;
    }

    private static IEnumerable<SObject> ItemsOf(ID set) =>
        CorpusApiRuntime.All("DuplicateRecordItem").Where(i => DataCompatRuntime.AsId(i.GetStoredField("DuplicateRecordSetId")) == set);

    internal static void AfterInsert(SObject stored)
    {
        if (!IsSetData(stored)) return;
        var isSet = stored.ApiName == "DuplicateRecordSet";
        if (stored.GetStoredField("Name") == null)
            stored.PutInternal("Name", (isSet ? "DRS-" : "DRI-") + (++sequence).ToString("0000000000", CultureInfo.InvariantCulture));
        if (isSet) stored.PutInternal("RecordCount", 0);
        else Recount(DataCompatRuntime.AsId(stored.GetStoredField("DuplicateRecordSetId")));
    }

    internal static ID[] SetsOf(IEnumerable<SObject> records)
    {
        global::System.Collections.Generic.List<ID> sets = null;
        if (records != null)
            foreach (var r in records)
                if (r?.ApiName == "DuplicateRecordItem" && DataCompatRuntime.AsId(CorpusApiRuntime.Stored(r.Id)?.GetStoredField("DuplicateRecordSetId")) is { } set)
                    (sets ??= new()).Add(set);
        return sets?.Distinct().ToArray();
    }

    internal static void Recount(ID[] sets) { if (sets != null) foreach (var s in sets) Recount(s); }

    private static void Recount(ID set)
    {
        if (set != null && CorpusApiRuntime.Stored(set) is { } row) row.PutInternal("RecordCount", ItemsOf(set).Count());
    }
}
