namespace Apex.System;

// DML options, upsert keys and result shapes as observed on a live org.
internal static class Wide22BDml
{
    internal static string Show(object v) => v switch { null => "null", bool b => b ? "true" : "false", _ => v.ToString() };

    internal static string Items<T>(IEnumerable<T> items) => "(" + string.Join(", ", (items ?? Enumerable.Empty<T>()).Select(i => Show(i))) + ")";

    internal static Database.DMLOptions Required(Database.DMLOptions options)
    {
        if (options == null) throw new NullPointerException("Argument 2 cannot be null");
        var header = options.assignmentRuleHeader;
        if (string.IsNullOrEmpty(header?.assignmentRuleId)) return options;
        if (header.useDefaultRule ?? false) throw new UnexpectedException("Cannot specify both useDefaultRule=true and a specific assignmentRuleId in the AssignmentRule Header");
        if (!global::System.Text.RegularExpressions.Regex.IsMatch(header.assignmentRuleId, "^[A-Za-z0-9]{15}([A-Za-z0-9]{3})?$")) throw new UnexpectedException("bad id " + header.assignmentRuleId);
        return options;
    }

    internal static string UpsertKey(List<SObject> records, SObjectField field)
    {
        var describe = field?.getDescribe();
        if (CorpusApiRuntime.IsDeletedHandler == null) return describe?.getName();
        if (field == null) throw new NullPointerException("Argument 2 cannot be null");
        if (describe == null) return null;
        var name = describe.getName();
        var owner = describe.getSObjectType()?.ToString();
        var type = records?.FirstOrDefault(r => r != null)?.ApiName;
        if (owner != null && type != null && !string.Equals(owner, type, StringComparison.OrdinalIgnoreCase) && OrgACompat.Object(owner) != null && OrgACompat.Object(type) != null)
            throw new TypeException("Expected field from SObject type " + type + " but found " + name + " from " + owner);
        if (name != "Id" && describe.KnownNoKey) throw new SObjectException("Invalid field for upsert, must be an External Id custom or standard indexed field: " + name);
        return name;
    }

    internal static string NoDuplicateRules(string o) => o switch
    {
        "Opportunity" or "Case" or "Campaign" or "Product2" or "User" or "Asset" or "Task" or "Event" => "The FindDuplicates API doesn't support the " + o + " object.",
        "Individual" => "No duplicate rules are defined for the Individual object.",
        _ => "No active duplicate rules are defined for the " + o + " object type."
    };

    internal static Database.Error Reword(SObject r, bool inserting, Database.Error error)
    {
        if (error == null || !inserting || error.statusCode != StatusCode.REQUIRED_FIELD_MISSING) return error;
        ID Id(string f) => DataCompatRuntime.AsId(r.GetStoredField(f));
        if (r.ApiName == "Order" && error.getFields().Contains("AccountId") && Id("ContractId") == null && !r.GetParents().Any())
            return Wide11BCompat.Error(StatusCode.REQUIRED_FIELD_MISSING, "Select an account.");
        if (r.ApiName == "CampaignMember" && error.getFields().Contains("CampaignId"))
            return Wide11BCompat.Error(StatusCode.REQUIRED_FIELD_MISSING, "Attempted to add a campaign member where either the member id '"
                + ((Id("ContactId") ?? Id("LeadId") ?? Id("AccountId"))?.to15() ?? "null") + "' or the campaign id 'null' is null.");
        return error;
    }

    private sealed class OneRecord : List<SObject> { }

    internal static List<SObject> Single(SObject record) => record == null ? new OneRecord { record } : new List<SObject> { record };

    internal static void NoNulls(List<SObject> records)
    {
        if (records == null || records is OneRecord || CorpusApiRuntime.IsDeletedHandler == null) return;
        for (var i = 0; i < records.Count; i++)
            if (records[i] == null) throw new ListException("DML statement found null SObject at position " + i);
    }

    internal static void RequireIds(List<SObject> records, bool deleting)
    {
        if (records == null || CorpusApiRuntime.IsDeletedHandler == null || SecurityRuntime.InEngine) return;
        NoNulls(records);
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i] == null || records[i].Id != null) continue;
            var text = "Invalid id at index " + i + ": null";
            if (deleting) throw new ListException(text);
            throw new StringException(text);
        }
    }

    // Failed deletes and undeletes report the Id they were given.
    internal static List<T> Shape<T>(List<SObject> records, List<T> results, bool deleting) where T : Database.SaveResult
    {
        if (records == null || results == null || records.Count != results.Count) return results;
        for (var i = 0; i < results.Count; i++)
        {
            if (results[i] is not { success: false } r || records[i]?.Id is not { } id) continue;
            var error = r.errors?.FirstOrDefault();
            if (deleting)
            {
                if (error?.message != "Record does not exist") continue;
                error.statusCode = StatusCode.INVALID_CROSS_REFERENCE_KEY;
                error.message = "invalid cross reference id";
            }
            if (string.IsNullOrEmpty(r.id)) r.id = id.ToString();
        }
        return results;
    }

    // An upsert by external id that carries an Id is an insert when the key matches nothing.
    internal static bool UnmatchedKey(SObject r, string field, object value)
    {
        if (value is not string text || r.ApiName.Contains("__") || field.Contains("__")) return false;
        var found = LocalDatabase.QueryHandler("SELECT Id FROM " + r.ApiName + " WHERE " + field + " = '" + text.Replace("'", "\\'") + "' LIMIT 1", new Map<string, object>());
        return found != null && found.size() == 0;
    }

    // A matched row that fails keeps the Id in its result only.
    internal static List<Database.UpsertResult> Matched(List<SObject> records, ID[] matches, Func<List<Database.UpsertResult>> run)
    {
        if (matches.All(m => m == null)) return run();
        List<Database.UpsertResult> results;
        try { results = run(); }
        catch (DmlException e)
        {
            for (var i = 0; i < matches.Length; i++) if (matches[i] != null) records[i].DropField("Id");
            var clean = e.WithoutIds(matches);
            if (clean == null) throw;
            throw clean;
        }
        if (results != null && results.Count == matches.Length)
            for (var i = 0; i < matches.Length; i++)
            {
                if (matches[i] == null || results[i] is not { success: false } r) continue;
                if (string.IsNullOrEmpty(r.id)) r.id = matches[i].ToString();
                records[i].DropField("Id");
            }
        return results;
    }

    internal static object Json(object value)
    {
        static Dictionary<string, object> Obj(params (string, object)[] pairs) => pairs.ToDictionary(p => p.Item1, p => p.Item2 is ApexBoolean b ? b.v : p.Item2);
        static object Errors(List<Database.Error> errors) => (errors ?? new()).Select(Json).ToList();
        switch (value)
        {
            case Database.Error e:
                return Obj(("statusCode", e.statusCode), ("message", e.message), ("fields", e.getFields().Cast<object>().ToList()));
            case Database.SaveResult r:
                var d = new Dictionary<string, object>();
                if (!string.IsNullOrEmpty(r.id)) d["id"] = r.id;
                d["success"] = r.success;
                if (!(r is Database.UndeleteResult && r.success)) d["errors"] = Errors(r.errors);
                if (r is Database.UpsertResult u) d["created"] = u.created;
                return d;
            case Database.MergeResult m:
                return Obj(("errors", m.success ? null : Errors(m.errors)), ("id", m.mergedId?.ToString()), ("mergedRecordIds", (m.mergedRecordIds ?? new()).Cast<object>().ToList()),
                    ("success", m.success), ("updatedRelatedIds", (m.updatedRelatedIds ?? new()).Cast<object>().ToList()));
            case Database.DMLOptions o:
                return Obj(("OptAllOrNone", o.OptAllOrNone), ("LocalizeErrors", o.LocalizeErrors), ("LocaleOptions", o.LocaleOptions),
                    ("EmailHeader", Json(o.emailHeader)), ("DuplicateRuleHeader", Json(o.duplicateRuleHeader)),
                    ("AssignmentRuleHeader", Json(o.assignmentRuleHeader)), ("AllowFieldTruncation", o.AllowFieldTruncation));
            case Database.EmailHeader h:
                return Obj(("TriggerUserEmail", h.triggerUserEmail), ("TriggerOtherEmail", h.triggerOtherEmail), ("TriggerAutoResponseEmail", h.triggerAutoResponseEmail));
            case Database.DuplicateRuleHeader h:
                return Obj(("RunAsCurrentUser", h.runAsCurrentUser), ("AllowSave", h.allowSave));
            case Database.AssignmentRuleHeader h:
                return Obj(("UseDefaultRule", h.useDefaultRule), ("AssignmentRuleId", h.assignmentRuleId));
        }
        return null;
    }

    // The longest value a field stores, when the schema is known well enough to cut it.
    internal static int Limit(string owner, string field)
    {
        if (SoqlCompat.Field(owner, field) is not { } f) return 0;
        if (f.getType() is not (DisplayType.EMAIL or DisplayType.STRING or DisplayType.TEXTAREA or DisplayType.PHONE or DisplayType.URL or DisplayType.PICKLIST or DisplayType.COMBOBOX)) return 0;
        if (f.isCalculated() || f.isAutoNumber()) return 0;
        if (f.Metadata is { } meta) return meta.IsNameField ? 80 : meta.Length ?? 0;
        if (owner.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) return f.getName() == "Name" ? 80 : 0;
        return f.KnownLength;
    }
}

public partial class DescribeFieldResult
{
    internal bool KnownNoKey => Metadata == null && OrgACompat.Find(objectType?.ToString(), @field.Name) is { } o && !o.Has(OrgACompat.F.IdLookup) && !isExternalID() && !isAutoNumber();
    internal int KnownLength => Org is { } o && o.Has(OrgACompat.F.Createable) ? getLength() : 0;
}

public partial class SObject
{
    // allowFieldTruncation cuts what is stored; the caller's record keeps its values.
    internal List<(string Field, string Held, string Cut)> TruncateForSave()
    {
        if (dmlOptions?.AllowFieldTruncation != true || ApiName == null || triggerReadOnly) return null;
        List<(string, string, string)> cut = null;
        foreach (var pair in fields)
        {
            if (pair.Value is not string text || text.Length == 0) continue;
            var max = Wide22BDml.Limit(ApiName, pair.Key);
            if (max <= 0 || text.Length <= max) continue;
            var trimmed = text.Trim();
            if (trimmed.Length <= max) continue;
            if (SoqlCompat.Field(ApiName, pair.Key)?.getType() == DisplayType.EMAIL && !Wide23BDml.CutEmail(ApiName, pair.Key, trimmed, max)) continue;
            (cut ??= new()).Add((pair.Key, text, trimmed.Substring(0, max)));
        }
        if (cut != null) foreach (var (f, _, c) in cut) fields[f] = c;
        return cut;
    }

    internal void RestoreTruncated(List<(string Field, string Held, string Cut)> cut)
    {
        if (Id != null && ReferenceEquals(this, TriggerDispatcher.Find(Id))) return;
        foreach (var (f, held, _) in cut) if (fields.ContainsKey(f)) fields[f] = held;
    }
}

public partial class Database
{
    public partial class DMLOptions
    {
        public ApexBoolean LocalizeErrors { get; set; }
        public ApexBoolean localizeErrors { get => LocalizeErrors; set => LocalizeErrors = value; }

        public override string ToString() => "DMLOptions:[AllowFieldTruncation=" + Wide22BDml.Show(AllowFieldTruncation)
            + ", AssignmentRuleHeader=" + (assignmentRuleHeader?.Set == true ? assignmentRuleHeader.ToString() : "null")
            + ", DuplicateRuleHeader=" + (duplicateRuleHeader?.Set == true ? duplicateRuleHeader.ToString() : "null")
            + ", EmailHeader=" + (emailHeader?.Set == true ? emailHeader.ToString() : "null")
            + ", LocaleOptions=" + Wide22BDml.Show(LocaleOptions) + ", LocalizeErrors=" + Wide22BDml.Show(LocalizeErrors)
            + ", OptAllOrNone=" + Wide22BDml.Show(OptAllOrNone) + "]";
    }

    public partial class AssignmentRuleHeader
    {
        internal bool Set => assignmentRuleId != null || useDefaultRule is not null;
        public override string ToString() => "AssignmentRuleHeader:[AssignmentRuleId=" + Wide22BDml.Show(assignmentRuleId) + ", UseDefaultRule=" + Wide22BDml.Show(useDefaultRule) + "]";
    }

    public partial class DuplicateRuleHeader
    {
        internal bool Set => allowSave is not null || runAsCurrentUser is not null;
        public override string ToString() => "DuplicateRuleHeader:[AllowSave=" + Wide22BDml.Show(allowSave) + ", RunAsCurrentUser=" + Wide22BDml.Show(runAsCurrentUser) + "]";
    }

    public partial class EmailHeader
    {
        internal bool Set => triggerAutoResponseEmail is not null || triggerOtherEmail is not null || triggerUserEmail is not null;
        public override string ToString() => "EmailHeader:[TriggerAutoResponseEmail=" + Wide22BDml.Show(triggerAutoResponseEmail)
            + ", TriggerOtherEmail=" + Wide22BDml.Show(triggerOtherEmail) + ", TriggerUserEmail=" + Wide22BDml.Show(triggerUserEmail) + "]";
    }

    public partial class Error
    {
        public override string ToString() => "Database.Error[getFields=" + Wide22BDml.Items(getFields()) + ";getMessage=" + Wide22BDml.Show(message)
            + ";getStatusCode=" + Wide22BDml.Show(statusCode) + ";]";
    }

    public partial class MergeResult
    {
        public override string ToString() => "Database.MergeResult[getErrors=" + (success ? "null" : Wide22BDml.Items(errors)) + ";getId=" + Wide22BDml.Show(mergedId)
            + ";getMergedRecordIds=" + Wide22BDml.Items(mergedRecordIds) + ";getUpdatedRelatedIds=" + Wide22BDml.Items(updatedRelatedIds) + ";isSuccess=" + Wide22BDml.Show(success) + ";]";
    }

    public partial class SaveResult
    {
        public override string ToString() => "Database." + GetType().Name + "[getErrors=" + (this is UndeleteResult && success ? "null" : Wide22BDml.Items(getErrors())) + ";getId=" + (string.IsNullOrEmpty(id) ? "null" : id) + ";"
            + (this is UpsertResult u ? "isCreated=" + Wide22BDml.Show(u.created) + ";" : "") + "isSuccess=" + Wide22BDml.Show(success) + ";]";
    }
}

public partial class DmlException
{
    internal DmlException WithoutIds(ID[] matches)
    {
        bool Hit(int i, string id) => i >= 0 && i < matches.Length && matches[i] != null && id != null;
        if (dmlErrors.Count == 0 || !dmlErrors.Any(d => Hit(d.Index, d.Id))) return null;
        var (at, first, error) = dmlErrors[0];
        var clean = new DmlException(Hit(at, first) && Message.StartsWith("Upsert failed.", StringComparison.Ordinal) ? TriggerDispatcher.DmlMessage("upsert", at, null, error) : Message) { rowTypes = rowTypes };
        foreach (var d in dmlErrors) clean.AddDmlError(d.Index, Hit(d.Index, d.Id) ? null : d.Id, d.Error);
        return clean;
    }
}
