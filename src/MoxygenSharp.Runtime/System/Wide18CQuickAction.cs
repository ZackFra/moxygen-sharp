using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Apex.System;

// Quick actions defined by the project's quickActions metadata.
public static partial class QuickAction
{
    private sealed class Def
    {
        public string Name, Id, Context, Target, Parent, Type, Label, Success, RecordType;
        public XElement Xml;
        public string Get(string tag) => SetupMetadata.Text(Xml, tag);
    }

    private static Def[] defs;

    private static Def[] Defs => defs ??= SetupMetadata.Of("QuickAction").Select((e, i) =>
    {
        var d = new Def { Name = e.Name, Id = "09DMDT" + (i + 1).ToString("000000000"), Xml = e.Xml };
        var dot = e.Name.IndexOf('.');
        d.Context = dot < 0 ? null : e.Name[..dot];
        d.Type = d.Get("type");
        d.Target = d.Get("targetObject") ?? (d.Type == "Update" ? d.Context : d.Type is "LogACall" ? "Task" : null);
        d.Label = d.Get("label") ?? d.Get("standardLabel") ?? e.Name[(dot + 1)..];
        d.Success = d.Get("successMessage");
        if (d.Target != null && SchemaCatalog.Contains(d.Target))
        {
            var fields = SoqlCompat.FieldsOf(d.Target);
            if (d.Get("targetParentField") is { } parent)
                d.Parent = fields.get(parent) != null ? fields.get(parent).getDescribe().getName() : fields.get(parent + "Id")?.getDescribe().getName() ?? parent;
            if (d.Get("targetRecordType") is { } rt)
                d.RecordType = RecordTypeCatalog.InfosFor(d.Target).FirstOrDefault(r => string.Equals(r.DeveloperName, rt[(rt.IndexOf('.') + 1)..], StringComparison.OrdinalIgnoreCase))?.Id?.ToString();
        }
        return d;
    }).ToArray();

    private static Def Find(string name) => Defs.FirstOrDefault(d => d.Name == name);

    private static string N(object v) => Wide18CFlow.Text(v);

    private static List<DescribeAvailableQuickActionResult> Available(string parentType)
    {
        if (parentType != null && parentType != "Global" && !parentType.Contains("__") && !SchemaCatalog.Contains(parentType) && StandardCatalog.Get(parentType) == null)
            throw new SecurityException($"sObject type '{parentType}' is not supported. If you are attempting to use a custom object, be sure to append the '__c' after the entity name. Please reference your WSDL or the describe call for the appropriate names.");
        var global = parentType is null or "Global";
        return new(Defs.Where(d => d.Context == null || !global && string.Equals(d.Context, parentType, StringComparison.OrdinalIgnoreCase))
            .OrderBy(d => d.Context != null).Select(d => new DescribeAvailableQuickActionResult { actionEnumOrId = d.Id, label = d.Label, name = d.Name, type = d.Type }));
    }

    private static List<DescribeQuickActionResult> Describe(List<string> names) => new(Wide9MCompat.Arg(names, 1).Select(Find).Where(d => d != null).Select(d => new DescribeQuickActionResult
    {
        actionEnumOrId = d.Id, name = d.Name, label = d.Label, type = d.Type, sourceSobjectType = d.Context, targetSobjectType = d.Target,
        targetParentField = d.Parent, targetRecordTypeId = d.RecordType, flowDevName = d.Get("flowDefinition"),
        height = d.Xml.Int("height"), width = d.Xml.Int("width"), iconName = d.Get("icon"),
        lightningComponentBundleName = d.Get("lightningComponent"), lightningWebComponentBundleName = d.Get("lightningWebComponent"), visualforcePageName = d.Get("page"),
        showQuickActionLcHeader = true, showQuickActionVfHeader = true
    }));

    private static IEnumerable<(string Field, object Value)> Defaults(Def d)
    {
        foreach (var o in d.Xml.All("fieldOverrides"))
        {
            var field = o.Str("field");
            var f = field == null ? null : SoqlCompat.Field(d.Target, field);
            if (f == null) continue;
            object value = o.Str("literalValue");
            try
            {
                if (value == null && o.Str("formula") is { } formula)
                {
                    var literal = Regex.Match(formula, "^[\"']([^\"']*)[\"']$");
                    value = literal.Success ? literal.Groups[1].Value
                        : FormulaRuntime.EvaluateFlowFormula(formula, f.getType(), null, Array.Empty<(string, DisplayType, object, object, bool)>(), Array.Empty<string>(), true);
                }
                value = FlowValues.Coerce(value, f.getType());
            }
            catch (global::System.Exception) { continue; }
            if (value != null) yield return (f.getName(), value);
        }
    }

    private static QuickActionResult Perform(QuickActionRequest request, bool allOrNothing, int row)
    {
        Wide9MCompat.Arg(request, 1);
        // Projects without quick action metadata keep the permissive stub.
        if (Defs.Length == 0) return new() { contextId = request.contextId };
        if (request.quickActionName == null) throw new UnexpectedException("action type cannot be null");
        var d = Find(request.quickActionName) ?? throw new UnexpectedException($"QuickAction {request.quickActionName} is not accessible");
        if (d.Context != null && request.contextId == null) throw new UnexpectedException($"performQuickAction for {d.Name} requires a parent object");
        if (d.Type is not ("Create" or "Update" or "LogACall")) return new() { contextId = request.contextId };
        if (request.record == null) throw new UnexpectedException($"PerformAction of type {d.Type} requires a record");
        if (d.Target != null && !string.Equals(d.Target, request.record.ApiName, StringComparison.OrdinalIgnoreCase))
            throw new UnexpectedException($"Record for QuickAction {d.Name} should be of type {d.Target} but got {request.record.ApiName}");

        var record = FlowValues.Clone(request.record);
        var update = d.Type == "Update";
        var context = request.contextId == null ? null : ID.valueOf(request.contextId);
        if (update) record.Id = context;
        else
        {
            if (d.Parent != null && context != null) record.put(d.Parent, context);
            if (d.RecordType != null && record.GetStoredField("RecordTypeId") == null) record.put("RecordTypeId", ID.valueOf(d.RecordType));
            foreach (var (field, value) in Defaults(d))
                if (record.GetStoredField(field) == null) record.put(field, value);
        }
        var saved = update ? Database.update(record, false) : Database.insert(record, false);
        var result = new QuickActionResult { contextId = update ? null : request.contextId, success = saved.isSuccess() };
        if (!saved.isSuccess())
        {
            result.errors = saved.getErrors();
            if (allOrNothing) throw TriggerDispatcher.DmlFailure("PerformQuickAction", row, null, result.errors[0]);
            result.ids = null;
            result.contextId = null;
            return result;
        }
        result.created = !update;
        result.ids.add(saved.getId().ToString());
        result.successMessage = d.Success ?? SchemaCatalog.GetType(record.ApiName).getDescribe().getLabel() + (update ? " edited." : " created.");
        return result;
    }

    public static QuickActionTemplateResult retrieveQuickActionTemplate(string quickActionName, ID contextId)
    {
        var d = Find(quickActionName);
        if (d?.Target == null || !SchemaCatalog.Contains(d.Target)) return null;
        var record = SchemaCatalog.NewSObject(d.Target);
        foreach (var (field, value) in Defaults(d)) record.put(field, value);
        return new QuickActionTemplateResult { contextId = contextId?.ToString(), defaultValues = record, defaultValueFormulas = new AggregateResult(), success = true };
    }

    public static List<QuickActionTemplateResult> retrieveQuickActionTemplates(List<string> quickActionNames, ID contextId) =>
        new(Wide9MCompat.Arg(quickActionNames, 1).Select(n => retrieveQuickActionTemplate(n, contextId)).Where(t => t != null));

    public class QuickActionTemplateResult
    {
        internal string contextId;
        internal SObject defaultValues;
        internal AggregateResult defaultValueFormulas;
        internal bool success;
        public string getContextId() => contextId;
        public SObject getDefaultValues() => defaultValues;
        public AggregateResult getDefaultValueFormulas() => defaultValueFormulas;
        public List<Database.Error> getErrors() => null;
        public bool isSuccess() => success;
        public override string ToString() => $"QuickAction.QuickActionTemplateResult[getContextId={N(contextId)};getDefaultValueFormulas={N(defaultValueFormulas)};getDefaultValues={N(defaultValues)};getErrors=null;isSuccess={N(success)};]";
    }

    public partial class DescribeAvailableQuickActionResult
    {
        public override string ToString() => $"QuickAction.DescribeAvailableQuickActionResult[getActionEnumOrId={N(actionEnumOrId)};getLabel={N(label)};getName={N(name)};getType={N(type)};]";
    }

    public partial class DescribeQuickActionResult
    {
        public string getContextSobjectType() => sourceSobjectType;
    }

    public partial class QuickActionRequest
    {
        public override string ToString() => $"QuickAction.QuickActionRequest[getContextId={N(contextId)};getQuickActionName={N(quickActionName)};getRecord={N(record)};]";
    }

    public partial class QuickActionResult
    {
        public override string ToString() => $"QuickAction.QuickActionResult[getContextId={N(contextId)};getErrors={N(errors)};getIds={N(ids)};getSuccessMessage={N(successMessage)};isCreated={N(created)};isSuccess={N(success)};]";
    }
}

public static partial class Metadata
{
    private static readonly Dictionary<string, (string Description, bool Protected)> Notes = new(StringComparer.OrdinalIgnoreCase);

    public static void RegisterNote(string name, string description, bool isProtected) => Notes[name] = (description, isProtected);

    private static string N(object v) => Wide18CFlow.Text(v);

    public partial class CustomMetadata
    {
        public override string ToString() => $"CustomMetadata:[Metadata.fullName={N(fullName)}, description={N(description)}, label={N(label)}, protected_x={N(protected_x)}, values={N(values)}]";
    }

    public partial class CustomMetadataValue
    {
        public override string ToString() => $"CustomMetadataValue:[field={N(@field)}, value={N(value)}]";
    }

    public partial class DeployContainer
    {
        private void Add(MetadataComponent md)
        {
            if (md == null) throw new NullPointerException("Cannot add null in deploy container");
            if (!items.Any(i => ReferenceEquals(i, md))) items.add(md);
        }

        private List<MetadataComponent> View() => new(items) { Frozen = true };

        public override string ToString() => "DeployContainer:[components={" + string.Join(", ", items.GroupBy(i => i.GetType().Name).Select(g => g.Key + "=(" + string.Join(", ", g) + ")")) + "}]";
    }

    public static partial class Operations
    {
        public static List<MetadataComponent> retrieve(MetadataType? type, List<string> fullNames) =>
            type == null ? throw Missing("null") : retrieve(type.Value, fullNames);

        private static TypeException Missing(string type) =>
            new($"Error retrieving metadata for entities of type: {type}. Error message: type and fullNames must be specified for items to read");

        private static CustomMetadata ReadCustom(string name)
        {
            var parts = name.Split('.');
            if (parts.Length != 2) return null;
            var stem = parts[0].EndsWith("__mdt", StringComparison.OrdinalIgnoreCase) ? parts[0][..^5] : parts[0];
            var type = stem + "__mdt";
            if (!SchemaCatalog.Contains(type)) return null;
            var row = ConfigCompat.FindMetadata<SObject>(type, parts[1]);
            if (row == null) return null;
            Notes.TryGetValue(stem + "." + parts[1], out var note);
            var md = new CustomMetadata { fullName = name, label = row.get("MasterLabel") as string, description = note.Description, protected_x = note.Protected };
            var populated = row.getPopulatedFieldsAsMap();
            var names = SoqlCompat.FieldsOf(type).Values.Select(f => f.getDescribe().getName()).Concat(populated.Keys)
                .Where(k => k.EndsWith("__c", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(k => k, StringComparer.OrdinalIgnoreCase);
            foreach (var k in names) md.values.add(new CustomMetadataValue { field = k, value = row.GetStoredField(k) });
            return md;
        }
    }
}
