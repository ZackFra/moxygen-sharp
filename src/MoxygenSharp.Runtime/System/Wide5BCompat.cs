namespace Apex.System;

public partial class SObject
{
    // Child relationships every custom object shares.
    public List<Apex.SObjects.ContentDocumentLink> ContentDocumentLinks => StandardCustomFieldAccess.Children<Apex.SObjects.ContentDocumentLink>(this, "ContentDocumentLinks");
    public List<Apex.SObjects.Attachment> Attachments => StandardCustomFieldAccess.Children<Apex.SObjects.Attachment>(this, "Attachments");
    public List<Apex.SObjects.Note> Notes => StandardCustomFieldAccess.Children<Apex.SObjects.Note>(this, "Notes");
}

public static partial class Reports
{
    public class ReportType
    {
        private string vType, vLabel;
        public string getType() => vType;
        public void setType(string value) => vType = value;
        public string getLabel() => vLabel;
        public void setLabel(string value) => vLabel = value;
    }

    public class StandardDateFilter
    {
        private string vColumn, vDuration, vStart, vEnd;
        public string getColumn() => vColumn;
        public void setColumn(string value) => vColumn = value;
        public string getDurationValue() => vDuration;
        public void setDurationValue(string value) => vDuration = value;
        public string getStartDate() => vStart;
        public void setStartDate(string value) => vStart = value;
        public string getEndDate() => vEnd;
        public void setEndDate(string value) => vEnd = value;
    }

    public partial class ReportMetadata
    {
        private ReportType vReportType;
        private StandardDateFilter vDateFilter;
        public ReportType getReportType() => vReportType;
        public void setReportType(ReportType value) => vReportType = value;
        public StandardDateFilter getStandardDateFilter() => vDateFilter;
        public void setStandardDateFilter(StandardDateFilter value) => vDateFilter = value;

        internal void ReadTypeAndDates(global::System.Xml.Linq.XElement x, string type)
        {
            vReportType = new ReportType();
            vReportType.setType(SetupMetadata.Text(x, "reportType"));
            vReportType.setLabel(SchemaCatalog.GetType(type).getDescribe().getLabelPlural());
            var frame = SetupMetadata.All(x, "timeFrameFilter").FirstOrDefault();
            if (frame == null) return;
            vDateFilter = new StandardDateFilter();
            vDateFilter.setColumn(SetupMetadata.Text(frame, "dateColumn"));
            var interval = SetupMetadata.Text(frame, "interval") ?? "INTERVAL_CUSTOM";
            vDateFilter.setDurationValue(interval.StartsWith("INTERVAL_") ? interval.Substring(9) : interval);
            vDateFilter.setStartDate(SetupMetadata.Text(frame, "startDate"));
            vDateFilter.setEndDate(SetupMetadata.Text(frame, "endDate"));
        }
    }
}

public partial class SObject
{
    // Loosely typed parents of metadata relationships.
    public string DeveloperName { get => TextField("DeveloperName"); set => put("DeveloperName", value); }
    public string MasterLabel { get => TextField("MasterLabel"); set => put("MasterLabel", value); }
    public string NamespacePrefix { get => TextField("NamespacePrefix"); set => put("NamespacePrefix", value); }
}

public static partial class CustomShareRuntime
{
    public static List<T> Histories<T>(SObject parent) where T : SObject => parent.getSObjects("Histories") is { } rows ? new List<T>(rows.OfType<T>()) : new List<T>();

    public static void RegisterHistory(string history, string parent)
    {
        if (!SchemaCatalog.Contains(parent)) return;
        SchemaCatalog.GetType(parent).getDescribe().AddChildRelationship(new ChildRelationshipDef("Histories", history, "ParentId"));
    }
}

public partial class DmlException
{
    public override List<SObjectField> getDmlFields(int i)
    {
        var (index, id, error) = DmlError(i);
        if (error.getFields().Count == 0 || getNumDml() > 1) return null;
        var list = new List<SObjectField>();
        var type = !string.IsNullOrEmpty(id) ? SchemaCatalog.TypeFromId(ID.valueOf(id))
            : rowTypes != null && index >= 0 && index < rowTypes.Length && rowTypes[index] != null ? SchemaCatalog.GetType(rowTypes[index]) : null;
        var map = type?.getDescribe().fields.getMap();
        foreach (var f in error.getFields()) if (map?.get(f) is { } token) list.add(token);
        return list;
    }
}

public static partial class FormulaRuntime
{
    private static readonly (DisplayType Type, string Name)[] ResultKinds =
    {
        (DisplayType.BOOLEAN, "Boolean"), (DisplayType.DOUBLE, "Number"), (DisplayType.DATE, "Date"),
        (DisplayType.DATETIME, "Datetime"), (DisplayType.TIME, "Time"), (DisplayType.STRING, "Text")
    };

    // Reports a result of another type the way Salesforce words it.
    internal static FormulaValidationException InvalidFormula(string text, string formula, Dictionary<string, object> types, bool zero, DisplayType expected)
    {
        var want = ResultKinds.FirstOrDefault(k => k.Type == expected).Name;
        if (want != null)
            foreach (var (type, name) in ResultKinds)
                if (type != expected && SformulaHost.TryCompile(formula, types, zero, ReturnType(type), null, out _))
                    return new FormulaValidationException($"Formula result is data type ({name}), incompatible with expected data type ({want}).");
        return new FormulaValidationException("Invalid formula: " + text);
    }
}

// Workflow rules with immediate field updates.
public static partial class ApprovalRuntime
{
    private sealed class WorkflowRule
    {
        public string Trigger;
        public Criteria Criteria;
        public global::System.Collections.Generic.List<string> Actions;
    }

    private static readonly Dictionary<string, global::System.Collections.Generic.List<WorkflowRule>> Workflows = new(StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> WorkflowBusy = new();

    private static void RegisterRules(string objectName, global::System.Xml.Linq.XElement root)
    {
        var rules = new global::System.Collections.Generic.List<WorkflowRule>();
        foreach (var element in Children(root, "rules"))
        {
            if (!Flag(element, "active")) continue;
            var actions = Children(element, "actions").Where(a => Is(Read(a, "type"), "FieldUpdate")).Select(a => Read(a, "name")).ToList();
            var criteria = ParseCriteria(objectName, "workflow:" + Read(element, "fullName"), element);
            if (actions.Count == 0 || criteria == null) continue;
            rules.Add(new WorkflowRule { Trigger = Read(element, "triggerType") ?? "onCreateOnly", Criteria = criteria, Actions = actions });
        }
        if (rules.Count > 0) Workflows[objectName] = rules;
        else Workflows.Remove(objectName);
    }

    internal static bool HasWorkflow(List<SObject> records, string operation) =>
        Workflows.Count > 0 && records != null && operation is "insert" or "update" &&
        records.Any(r => r?.ApiName != null && Workflows.ContainsKey(r.ApiName));

    internal static void FireWorkflow(List<SObject> records, string operation, List<SObject> olds)
    {
        if (!HasWorkflow(records, operation)) return;
        for (var i = 0; i < records.Count; i++)
        {
            var row = records[i];
            if (row?.Id == null || !Workflows.TryGetValue(row.ApiName, out var rules)) continue;
            var key = row.Id.ToString();
            if (!WorkflowBusy.Add(key)) continue;
            try
            {
                var stored = Find(row.Id) ?? row;
                var prior = olds != null && i < olds.Count ? olds[i] : null;
                var patch = SchemaCatalog.NewSObject(stored.ApiName);
                patch.Id = stored.Id;
                var changed = false;
                var fields = stored.getSObjectType().getDescribe().fields.getMap();
                foreach (var rule in rules)
                {
                    var c = rule.Criteria;
                    c.Compiled ??= FormulaRuntime.CompileValidation(c.ObjectName, c.Name, c.Formula ?? FormulaRuntime.CriteriaFormula(c.ObjectName, c.Items, c.BooleanFilter));
                    if (prior != null && Is(rule.Trigger, "onCreateOnly")) continue;
                    if (!FormulaRuntime.ValidationFails(c.Compiled, stored, prior)) continue;
                    if (prior != null && Is(rule.Trigger, "onCreateOrTriggeringUpdate") && FormulaRuntime.ValidationFails(c.Compiled, prior, prior)) continue;
                    foreach (var action in rule.Actions)
                    {
                        if (!FieldUpdates.TryGetValue(stored.ApiName + "." + action, out var update) || update.Field == null || !string.IsNullOrEmpty(update.TargetObject)) continue;
                        var field = StripObject(update.Field);
                        var describe = (fields.get(field) ?? fields.get(field + "Id"))?.getDescribe();
                        if (describe == null) continue;
                        var name = describe.getName();
                        var current = stored.get(name);
                        if (!TryValue(update, stored, describe, current, out var value)) continue;
                        if (Equals(current?.ToString(), value?.ToString())) continue;
                        patch.put(name, value);
                        changed = true;
                    }
                }
                if (changed) Database.UpdateWithoutLimits(new List<SObject> { patch }, true);
            }
            finally { WorkflowBusy.Remove(key); }
        }
    }
}

public partial class SObject
{
    // A deserialized record carries only the relationships its JSON held.
    internal bool FromJson;
}

public partial class Database
{
    private static bool UnknownRow(SObject record)
    {
        if (record?.Id == null || record.ApiName == null || SchemaCatalog.StoredInHandler == null) return false;
        if (CorpusApiRuntime.IsDeletedHandler?.Invoke(record.Id) == true) return true;
        if (SchemaCatalog.StoredInHandler(record.ApiName, record.Id)) return false;
        return CorpusApiRuntime.Stored(record.Id) == null && !SchemaCatalog.StoredInHandler(record.ApiName, record.Id);
    }

    // A partial undelete reports ids that match no record and restores the rest.
    private static List<UndeleteResult> UndeleteKnown(List<ID> ids, List<SObject> records)
    {
        if (CorpusApiRuntime.IsDeletedHandler == null) return null;
        for (var i = 0; i < records.Count; i++) if (records[i] == null && ids[i] == null) return null;
        if (!records.Any(r => r == null)) return null;
        var known = new List<SObject>(records.Where(r => r != null));
        var restored = known.Count == 0 ? new List<UndeleteResult>() : undelete(known, false);
        var merged = new List<UndeleteResult>();
        var cursor = 0;
        for (var i = 0; i < records.Count; i++)
        {
            if (records[i] != null) { merged.add(restored.get(cursor++)); continue; }
            var failed = new UndeleteResult { success = false, id = ids[i].ToString() };
            failed.errors.add(new Error { statusCode = "UNDELETE_FAILED", message = "Entity is not in the recycle bin" });
            merged.add(failed);
        }
        return merged;
    }

    private static Error MissingRow(SObject record) => record.Id == null
        ? new Error { statusCode = StatusCode.MISSING_ARGUMENT, message = "Id not specified in an update call" }
        : CorpusApiRuntime.IsDeletedHandler(record.Id)
            ? new Error { statusCode = StatusCode.ENTITY_IS_DELETED, message = "entity is deleted" }
            : new Error { statusCode = StatusCode.INVALID_CROSS_REFERENCE_KEY, message = "invalid cross reference id" };
}

public static partial class RecipesCompat
{
    private static readonly Dictionary<string, (string Label, string Description)> NotificationTypes = new(StringComparer.OrdinalIgnoreCase);

    public static void RegisterNotificationType(string name, string xml)
    {
        var root = global::System.Xml.Linq.XDocument.Parse(xml).Root;
        NotificationTypes[name] = (Text(root, "masterLabel") ?? name, Text(root, "description"));
        RegisterChannels(name, root);
    }

    private static void SeedNotificationTypes(string soql)
    {
        if (NotificationTypes.Count == 0 || soql.IndexOf("CustomNotificationType", StringComparison.OrdinalIgnoreCase) < 0) return;
        if (!SchemaCatalog.Contains("CustomNotificationType") || CorpusApiRuntime.All("CustomNotificationType").Any()) return;
        var prefix = Prefix("CustomNotificationType") ?? "0ML";
        var n = 0;
        foreach (var (name, t) in NotificationTypes.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
            FillNotification(name, Put("CustomNotificationType", prefix, ++n, ("DeveloperName", name), ("CustomNotifTypeName", t.Label), ("MasterLabel", t.Label), ("Description", t.Description), ("Language", "en_US")));
    }

    internal static void PermissionSetDefaults(SObject stored)
    {
        if (stored.ApiName != "PermissionSet") return;
        if (stored.GetStoredField("IsOwnedByProfile") == null) stored.put("IsOwnedByProfile", false);
        if (stored.GetStoredField("IsCustom") == null) stored.put("IsCustom", true);
        if (stored.GetStoredField("Type") == null) stored.put("Type", "Regular");
    }
}
