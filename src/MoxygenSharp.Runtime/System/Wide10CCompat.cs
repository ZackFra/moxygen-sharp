using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

internal static class Wide10CCompat
{
    // ---------- JSON ----------

    private static readonly Regex JsonNumber = new(@"^[+-]?(\d+\.?\d*|\.\d+)([eE][+-]?\d+)?$", RegexOptions.Compiled);

    // Typed JSON deserialization reports values it cannot convert as JSONException.
    internal static object JsonScalar(object value, global::System.Type type)
    {
        var text = value as string;
        if (type == typeof(bool))
        {
            try { return Convert.ToBoolean(value, CultureInfo.InvariantCulture); }
            catch (FormatException e) { throw new JSONException("Illegal value for boolean: " + text + " at [line:1, column:1]", e); }
        }
        try
        {
            if (type == typeof(int)) return Convert.ToInt32(value, CultureInfo.InvariantCulture);
            if (type == typeof(long)) return Convert.ToInt64(value, CultureInfo.InvariantCulture);
            if (type == typeof(short)) return Convert.ToInt16(value, CultureInfo.InvariantCulture);
            if (type == typeof(byte)) return Convert.ToByte(value, CultureInfo.InvariantCulture);
            if (type == typeof(double)) return Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (type == typeof(float)) return Convert.ToSingle(value, CultureInfo.InvariantCulture);
            if (text != null && text.IndexOfAny(new[] { 'e', 'E' }) > 0 && decimal.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var scaled)) return scaled;
            return Convert.ToDecimal(value, CultureInfo.InvariantCulture);
        }
        catch (global::System.Exception e) when (e is FormatException || e is OverflowException && text != null)
        {
            throw new JSONException(JsonMessage(text ?? Convert.ToString(value, CultureInfo.InvariantCulture), type) + " at [line:1, column:1]", e);
        }
    }

    private static string JsonMessage(string text, global::System.Type type)
    {
        if (type != typeof(decimal)) return "For input string: \"" + text + "\"";
        if (text.Length == 0) return "N/A";
        if (JsonNumber.IsMatch(text)) return "Value does not match expected type";
        var bad = text.FirstOrDefault(c => !char.IsAsciiDigit(c) && c is not ('.' or 'e' or 'E' or '+' or '-'));
        return bad == default ? "Value does not match expected type"
            : "Character " + bad + " is neither a decimal digit number, decimal point, nor \"e\" notation exponential mark.";
    }

    // ---------- Users ----------

    // The seeded running user has no stored UserType until a query filters on it.
    internal static void FillUserTypes(string soql)
    {
        if (soql.IndexOf("usertype", StringComparison.OrdinalIgnoreCase) < 0 || soql.IndexOf("where", StringComparison.OrdinalIgnoreCase) < 0) return;
        foreach (var user in CorpusApiRuntime.All("User"))
            if (user.GetStoredField("UserType") == null) user.PutInternal("UserType", "Standard");
    }
}

internal static partial class StandardRecordDefaults
{
    // Lengths and labels observed on a live org.
    private static readonly (string Owner, string Field, int Max, string Label)[] MoreLengths =
    {
        ("Contact", "Phone", 40, "Business Phone"),
        ("Contact", "MobilePhone", 40, "Mobile Phone"),
        ("Contact", "HomePhone", 40, "Home Phone"),
        ("Contact", "OtherPhone", 40, "Other Phone"),
        ("Contact", "Fax", 40, "Business Fax"),
        ("Contact", "AssistantPhone", 40, "Asst. Phone"),
        ("Contact", "AssistantName", 40, "Assistant's Name"),
        ("Lead", "Phone", 40, "Phone"),
        ("Lead", "MobilePhone", 40, "Mobile Phone"),
        ("Lead", "Fax", 40, "Fax"),
        ("Lead", "Website", 255, "Website"),
        ("Account", "Fax", 40, "Account Fax"),
        ("Account", "Website", 255, "Website"),
        ("Account", "TickerSymbol", 20, "Ticker Symbol"),
        ("Account", "Sic", 20, "SIC Code"),
        ("Case", "SuppliedPhone", 40, "Phone"),
        ("Case", "Subject", 255, "Subject"), ("Case", "SuppliedName", 80, "Name"), ("Case", "SuppliedCompany", 80, "Company"),
        ("Task", "Subject", 255, "Subject"), ("Event", "Subject", 255, "Subject"), ("Event", "Location", 255, "Location"),
        ("Contact", "Title", 128, "Title"), ("Contact", "Department", 80, "Department"), ("Lead", "Title", 128, "Title"),
        ("Account", "AccountNumber", 40, "Account Number"), ("Account", "Site", 80, "Account Site"),
        ("Opportunity", "NextStep", 255, "Next Step"), ("Asset", "Name", 255, "Asset Name"),
        ("Pricebook2", "Name", 255, "Price Book Name"), ("Product2", "ProductCode", 255, "Product Code"),
    };

    private static readonly Dictionary<string, (DescribeSObjectResult Describe, (string Field, string Prefix)[] Fields)> LookupCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> LookupTargets = new(StringComparer.OrdinalIgnoreCase) { "Account", "Contact", "Opportunity", "Case", "Lead", "Campaign" };

    private static (string Field, string Prefix)[] LookupsOf(string owner)
    {
        if (!SchemaCatalog.Contains(owner)) return Array.Empty<(string, string)>();
        var describe = SchemaCatalog.GetType(owner).getDescribe();
        if (LookupCache.TryGetValue(owner, out var hit) && ReferenceEquals(hit.Describe, describe)) return hit.Fields;
        var found = new global::System.Collections.Generic.List<(string, string)>();
        var governed = owner.EndsWith("__c", StringComparison.OrdinalIgnoreCase)
            ? ObjectMetadata.For(owner) != null && string.IsNullOrEmpty(SchemaCatalog.GetCustomSettingsType(owner))
            : SchemaCatalog.HasStandardCustomFields(owner);
        if (governed)
            foreach (var token in describe.fields.getMap().Values)
            {
                var f = token.getDescribe();
                if (f.getType() != DisplayType.REFERENCE || !f.isCustom() || f.Metadata == null) continue;
                var target = f.MetadataReferenceTo()?.Trim();
                if (target != null && LookupTargets.Contains(target) && SchemaCatalog.Contains(target))
                    found.Add((f.getName(), SchemaCatalog.GetType(target).getDescribe().getKeyPrefix()));
            }
        var fields = found.ToArray();
        LookupCache[owner] = (describe, fields);
        return fields;
    }

    internal static bool MayFailReferences(SObject r) => r?.ApiName != null && (r.GetStoredField("RecordTypeId") != null || LookupsOf(r.ApiName).Length > 0) && CheckReferences(r, r.Id == null) != null;

    internal static Database.Error CheckReferences(SObject r, bool inserting)
    {
        if (r?.ApiName == null || lenient > 0 || CorpusApiRuntime.IsDeletedHandler == null) return null;
        var lookups = LookupsOf(r.ApiName);
        var typed = r.GetStoredField("RecordTypeId") != null;
        if (lookups.Length == 0 && !typed) return null;
        SObject prior = null;
        if (inserting) { if (r.Id != null) return null; }
        else if (r.Id == null || (prior = CorpusApiRuntime.Stored(r.Id)) == null) return null;

        // A record type declared for another object cannot be assigned.
        if (typed && Changed(r, prior, "RecordTypeId") is { } type && RecordTypeCatalog.ForeignOwner(r.ApiName, type) != null)
            return Err(StatusCode.INVALID_CROSS_REFERENCE_KEY, "Record Type ID: this ID value isn't valid for the user: " + type.to15(), "RecordTypeId");

        foreach (var (field, prefix) in lookups)
        {
            if (Changed(r, prior, field) is not { } id) continue;
            var full = id.to15();
            if (!full.StartsWith(prefix, StringComparison.Ordinal)) continue;
            if (CorpusApiRuntime.IsDeleted(id)) return Err(StatusCode.ENTITY_IS_DELETED, "entity is deleted");
            if (CorpusApiRuntime.Stored(id) != null) continue;
            return Err(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, "insufficient access rights on cross-reference id: " + full);
        }
        return null;
    }
}

public static partial class RecordTypeCatalog
{
    // The object that owns a declared record type when it is not the given one.
    internal static string ForeignOwner(string objectName, ID id)
    {
        lock (Gate)
        {
            if (Custom.Count == 0 || string.IsNullOrEmpty(objectName)) return null;
            string owner = null;
            foreach (var (name, list) in Custom)
                foreach (var def in list)
                {
                    if (def.Id != id) continue;
                    if (string.Equals(name, objectName, StringComparison.OrdinalIgnoreCase)) return null;
                    owner = name;
                }
            return owner;
        }
    }
}

public static partial class Wide7BCompat
{
    // Standard objects that have no Name column.
    private static readonly HashSet<string> Nameless = new(("Case Task Event ContentVersion ContentDocument ContentDocumentLink AsyncApexJob " +
        "PermissionSetAssignment CronTrigger ProcessInstance GroupMember FeedItem CaseComment Note OpportunityContactRole").Split(' '), StringComparer.OrdinalIgnoreCase);

    private static void CheckName(string target, string name)
    {
        if (!SoqlCompat.Same(name, "Name") || !Nameless.Contains(target) || OrgACompat.Find(target, "Name") != null) return;
        throw new QueryException($"No such column '{name}' on entity '{target}'. If you are attempting to use a custom field, be sure to append the '__c' after the custom field name. Please reference your WSDL or the describe call for the appropriate names.");
    }
}

public static partial class Limits
{
    private static bool folding;
    private static int folded;

    // A conversion call is one DML statement with one row per lead; automation it fires still counts.
    internal static T AsConversion<T>(int leads, Func<T> work)
    {
        if (folding || leads == 0) return work();
        folding = true;
        folded = 0;
        try { return work(); }
        finally
        {
            folding = false;
            if (folded > 0) recordDml(leads);
        }
    }

    private static bool Fold()
    {
        if (!folding) return false;
        folded++;
        pendingWork = true;
        return true;
    }

    internal static bool Unfold()
    {
        var was = folding;
        folding = false;
        return was;
    }

    internal static void Refold(bool was) => folding = was;
}

internal static class Wide10CDelete
{
    // Cases, closed won opportunities and activated contracts keep their account from being deleted.
    internal static List<Database.DeleteResult> Delete(List<SObject> records, bool allOrNone, Func<List<SObject>, bool, List<Database.DeleteResult>> handler)
    {
        if (records == null || records.Count == 0 || DataCompatRuntime.StoreHandler == null ||
            !records.Any(r => r?.Id != null && r.Id.to15().StartsWith("001", StringComparison.Ordinal))) return handler(records, allOrNone);
        var blockers = new Dictionary<ID, (string Kind, global::System.Collections.Generic.List<string> Names)>();
        var batch = new HashSet<ID>(records.Where(r => r?.Id != null).Select(r => r.Id));
        foreach (var table in DataCompatRuntime.StoreHandler())
        {
            if (table.Key is not ("Case" or "Opportunity" or "Contract")) continue;
            foreach (var row in table.Value)
            {
                if (row == null || row.IsDeleted || batch.Contains(row.Id)) continue;
                if (DataCompatRuntime.AsId(row.GetStoredField("AccountId")) is not { } account || !batch.Contains(account)) continue;
                var (kind, name) = table.Key switch
                {
                    "Case" => ("because it is associated with the following cases.: ", Convert.ToString(row.GetStoredField("CaseNumber"))),
                    "Opportunity" when GeneratedFieldAccess.Flag(row.GetStoredField("IsWon")) == true =>
                        ("because some opportunities in that account were closed won. The opportunities that could not be deleted are shown below.: ", Convert.ToString(row.GetStoredField("Name"))),
                    "Contract" when Convert.ToString(row.GetStoredField("StatusCode")) == "Activated" =>
                        ("because it is associated with the following active contracts.: ", Convert.ToString(row.GetStoredField("ContractNumber"))),
                    _ => ((string)null, (string)null),
                };
                if (kind == null) continue;
                if (!blockers.TryGetValue(account, out var b)) blockers[account] = b = (kind, new());
                if (b.Kind == kind) b.Names.Add(name);
            }
        }
        if (blockers.Count == 0) return handler(records, allOrNone);

        var failures = new Database.Error[records.Count];
        for (var i = 0; i < records.Count; i++)
        {
            var id = records[i]?.Id;
            if (id == null || !blockers.TryGetValue(id, out var b) || TriggerDispatcher.Find(id) is not { IsDeleted: false } stored) continue;
            failures[i] = new Database.Error
            {
                statusCode = StatusCode.DELETE_FAILED,
                message = "Your attempt to delete " + Convert.ToString(stored.GetStoredField("Name")) + " could not be completed " + b.Kind + string.Join(", ", b.Names) + " "
            };
            if (allOrNone) throw TriggerDispatcher.DmlFailure("delete", i, id.ToString(), failures[i]);
        }
        var ready = new List<SObject>(records.Where((_, i) => failures[i] == null));
        var done = ready.Count == 0 ? new List<Database.DeleteResult>() : handler(ready, allOrNone);
        var results = new List<Database.DeleteResult>();
        var cursor = 0;
        for (var i = 0; i < records.Count; i++)
            results.add(failures[i] != null
                ? new Database.DeleteResult { success = false, id = records[i].Id.ToString(), errors = new List<Database.Error> { failures[i] } }
                : done[cursor++]);
        return results;
    }
}

public partial class Messaging
{
    private static ID MissingRecord(string text, params string[] prefixes)
    {
        if (text is not { Length: 15 or 18 } || !prefixes.Contains(text[..3])) return null;
        ID id;
        try { id = ID.valueOf(text); }
        catch (global::System.Exception) { return null; }
        return LoadRecord(id) == null ? id : null;
    }

    // Recipients and related records that do not exist fail the send.
    private static SendEmailResult MissingReference(SingleEmailMessage message)
    {
        if (message == null || CorpusApiRuntime.IsDeletedHandler == null) return null;
        if (MissingRecord(message.getTargetObjectId(), "003", "00Q") is { } target) return Failure("INVALID_CROSS_REFERENCE_KEY", "invalid cross reference id", "targetObjectId", target.ToString());
        return MissingRecord(message.getWhatId(), "001", "006", "500") != null ? Failure("INVALID_CROSS_REFERENCE_KEY", "invalid cross reference id") : null;
    }
}
