using System.Xml.Linq;
using static Apex.System.FlowValues;

namespace Apex.System;

public class FlowException : Exception
{
    public FlowException() { }
    public FlowException(string message) : base(message) { }
    public FlowException(global::System.Exception inner) : base(inner) { }
    public FlowException(string message, global::System.Exception inner) : base(message, inner) { }
}

public static class Flow
{
    public class Interview
    {
        private readonly FlowExecution execution;
        private bool started;
        private readonly Map<string, object> pending;

        public Interview(Map<string, object> values) : this(null, values) { }

        protected Interview(string name, Map<string, object> inputs)
        {
            var definition = FlowRuntime.Find(name) ?? throw new TypeException("Invalid type: Flow.Interview." + name);
            execution = new FlowExecution(definition, 0);
            pending = inputs ?? throw new NullPointerException("Argument initialValues cannot be null");
        }

        public static Interview createInterview(string name, Map<string, object> inputs) => new(Wide8ACompat.FlowName(null, name), inputs);
        public static Interview createInterview(string namespaceName, string name, Map<string, object> inputs) => new(Wide18CFlow.FlowName(namespaceName, name), inputs);
        public static Interview createInterview<T>(string name, Map<string, T> inputs) where T : class => createInterview(name, ApexCovariance.Up<Map<string, object>>(inputs));
        public static Interview createInterview<T>(string namespaceName, string name, Map<string, T> inputs) where T : class => createInterview(namespaceName, name, ApexCovariance.Up<Map<string, object>>(inputs));

        public void start()
        {
            if (started)
            {
                throw new FlowException("Interview already started.");
            }

            execution.ApplyInputs(pending);
            started = true;
            var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
            try
            {
                execution.Run();
            }
            catch
            {
                if (savepoint != null) LocalDatabase.RollbackHandler?.Invoke(savepoint);
                throw;
            }
        }

        public object getVariableValue(string name) => started ? execution.ReadOutput(name) : throw new FlowException("Interview not started");
    }
}

internal static class FlowXml
{
    internal static XElement Child(this XElement e, string name) => e?.Elements().FirstOrDefault(c => c.Name.LocalName == name);
    internal static IEnumerable<XElement> All(this XElement e, string name) => e == null ? Enumerable.Empty<XElement>() : e.Elements().Where(c => c.Name.LocalName == name);
    internal static string Str(this XElement e, string name) => e.Child(name)?.Value.Trim();
    internal static bool Flag(this XElement e, string name) => string.Equals(e.Str(name), "true", StringComparison.OrdinalIgnoreCase);
    internal static string Next(this XElement e, string name = "connector") => e.Child(name).Str("targetReference");
    internal static int? Int(this XElement e, string name) => int.TryParse(e.Str(name), out var v) ? v : null;
}

internal sealed class FlowVariable
{
    public string Name;
    public string DataType;
    public string ObjectType;
    public string ApexClass;
    public bool IsCollection;
    public bool IsInput;
    public bool IsOutput;
    public XElement Default;
}

internal sealed partial class FlowDefinition
{
    private static readonly HashSet<string> NodeKinds = new()
    {
        "assignments", "decisions", "loops", "recordLookups", "recordCreates", "recordUpdates", "recordDeletes",
        "subflows", "actionCalls", "customErrors", "recordRollbacks", "screens", "waits", "steps", "transforms",
        "collectionProcessors", "apexPluginCalls", "orchestratedStages"
    };

    public string Name;
    public string Label;
    public string Status;
    public string ProcessType;
    public string StartElement;
    public XElement Start;
    public int Order;
    public readonly Dictionary<string, FlowVariable> Variables = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, XElement> Constants = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, XElement> Formulas = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, XElement> Templates = new(StringComparer.OrdinalIgnoreCase);
    public readonly Dictionary<string, XElement> Nodes = new(StringComparer.OrdinalIgnoreCase);
    public readonly HashSet<string> Outcomes = new(StringComparer.OrdinalIgnoreCase);

    public bool Active => Status == "Active";
    public string TriggerType => Start.Str("triggerType");
    public string TriggerObject => Start.Str("object");

    public static FlowDefinition Parse(string name, string xml)
    {
        var root = XDocument.Parse(xml).Root;
        var flow = new FlowDefinition
        {
            Name = name,
            Label = root.Str("label") ?? name,
            Status = root.Str("status"),
            ProcessType = root.Str("processType"),
            Start = root.Child("start"),
            Order = root.Int("triggerOrder") ?? 1000
        };
        flow.StartElement = flow.Start.Next() ?? root.Str("startElementReference");
        flow.ReadProcess(root);

        foreach (var v in root.All("variables"))
        {
            var variable = new FlowVariable
            {
                Name = v.Str("name"),
                DataType = v.Str("dataType"),
                ObjectType = v.Str("objectType"),
                ApexClass = v.Str("apexClass"),
                IsCollection = v.Flag("isCollection"),
                IsInput = v.Flag("isInput"),
                IsOutput = v.Flag("isOutput"),
                Default = v.Child("value")
            };
            flow.Variables[variable.Name] = variable;
        }

        foreach (var c in root.All("constants")) flow.Constants[c.Str("name")] = c;
        foreach (var f in root.All("formulas")) flow.Formulas[f.Str("name")] = f;
        foreach (var t in root.All("textTemplates")) flow.Templates[t.Str("name")] = t;
        foreach (var node in root.Elements().Where(e => NodeKinds.Contains(e.Name.LocalName) && e.Str("name") != null))
        {
            flow.Nodes[node.Str("name")] = node;
            foreach (var rule in node.All("rules")) flow.Outcomes.Add(rule.Str("name"));
            foreach (var step in node.All("stageSteps")) if (step.Str("name") is { } stepName) flow.Nodes.TryAdd(stepName, step);
        }

        return flow;
    }
}

// Registry of flow metadata and dispatch of record-triggered flows.
public static partial class FlowRuntime
{
    private static readonly Dictionary<string, FlowDefinition> Flows = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, List<FlowDefinition>> Triggered = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<SObject, SObject> Prior = new(ReferenceEqualityComparer.Instance);
    private static int depth;

    public static void Register(string name, string xml)
    {
        var flow = FlowDefinition.Parse(name, xml);
        if (Flows.TryGetValue(name, out var existing) && existing.Active && !flow.Active)
        {
            return;
        }

        Flows[name] = flow;
        Triggered.Clear();
        foreach (var item in Flows.Values.Where(f => f.Active && f.TriggerObject != null &&
                     f.TriggerType is "RecordBeforeSave" or "RecordAfterSave" or "RecordBeforeDelete" or "PlatformEvent")
                     .OrderBy(f => f.Order).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (!Triggered.TryGetValue(item.TriggerObject, out var list))
            {
                Triggered[item.TriggerObject] = list = new List<FlowDefinition>();
            }

            list.Add(item);
        }
    }

    internal static FlowDefinition Find(string name) => name != null && Flows.TryGetValue(name, out var flow) ? flow : null;

    public static T Cast<T>(object value) => (T)ToClr(value, typeof(T));

    private static bool Matches(FlowDefinition flow, string operation)
    {
        var kind = flow.Start.Str("recordTriggerType");
        return operation switch
        {
            "insert" => flow.TriggerType != "RecordBeforeDelete" && kind is "Create" or "CreateAndUpdate",
            "update" => flow.TriggerType != "RecordBeforeDelete" && kind is "Update" or "CreateAndUpdate",
            "delete" => flow.TriggerType == "RecordBeforeDelete",
            _ => false
        };
    }

    internal static bool HasTriggers(List<SObject> records, string operation) =>
        Triggered.Count > 0 && records != null &&
        records.Any(r => r?.ApiName != null && Triggered.TryGetValue(r.ApiName, out var list) && list.Any(f => Matches(f, operation)));

    // The upsert path snapshots old rows after saving, so reuse the rows
    // captured before the save.
    internal static List<SObject> UpsertPrior(List<SObject> records) =>
        HasTriggers(records, "update") && records.Any(r => r != null && Prior.ContainsKey(r))
            ? new List<SObject>(records.Select(r => r != null && Prior.TryGetValue(r, out var p) ? p : Clone(FlowValues.Find(r?.Id) ?? r)))
            : null;

    internal static void Fire(List<SObject> records, string timing, string operation, List<SObject> oldRecords)
    {
        if (Triggered.Count == 0)
        {
            return;
        }

        var before = timing == "before";
        if (before && operation == "update" && oldRecords != null)
        {
            for (var i = 0; i < records.Count && i < oldRecords.Count; i++)
            {
                if (records[i] != null) Prior[records[i]] = oldRecords[i];
            }
        }

        var type = operation == "delete" ? "RecordBeforeDelete" : before ? "RecordBeforeSave" : "RecordAfterSave";
        if (operation == "delete" && !before)
        {
            return;
        }

        var groups = Enumerable.Range(0, records.Count)
            .Where(i => records[i]?.ApiName != null && Triggered.ContainsKey(records[i].ApiName))
            .GroupBy(i => records[i].ApiName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
        try
        {
            if (++depth > 16)
            {
                throw Failure(operation, 0, null, "CANNOT_EXECUTE_FLOW_TRIGGER", "Maximum flow trigger depth exceeded");
            }

            foreach (var group in groups)
            {
                foreach (var flow in Triggered[group.Key].Where(f => f.TriggerType == type && Matches(f, operation)).ToArray())
                {
                    var batch = flow.TriggerType == "RecordAfterSave" && !flow.IsProcess && group.Skip(1).Any() ? new global::System.Collections.Generic.List<FlowExecution.Member>() : null;
                    foreach (var i in group)
                    {
                        var record = records[i];
                        if (record.hasErrors() || (!before && record.Id == null))
                        {
                            continue;
                        }

                        var old = oldRecords != null && i < oldRecords.Count ? oldRecords[i] : null;
                        Run(flow, record, old, i, operation, before, batch);
                    }

                    if (batch is { Count: > 0 }) RunBulk(flow, batch);
                }
            }
        }
        finally
        {
            depth--;
            if (!before && operation == "update")
            {
                foreach (var record in records)
                {
                    if (record != null) Prior.Remove(record);
                }
            }
        }
    }

    internal static void DeliverEvents(SObject[] events)
    {
        ResumeWaits(events);
        if (Triggered.Count == 0 || events.Length == 0 || !Triggered.TryGetValue(events[0].ApiName, out var list)) return;
        foreach (var flow in list.Where(f => f.TriggerType == "PlatformEvent").ToArray())
        {
            foreach (var item in events)
            {
                var execution = new FlowExecution(flow, 0);
                execution.SetTrigger(Clone(item), null, true, false);
                try
                {
                    if (execution.MeetsEntryCriteria()) EventBusRuntime.RunFlow(item, () => execution.Run());
                }
                catch (global::System.Exception error) when (error is not (LimitException or AssertException))
                {
                    throw Failure("insert", 0, null, "CANNOT_EXECUTE_FLOW_TRIGGER",
                        "The \"" + flow.Label + "\" process failed. Give your Salesforce admin these details. " + error.Message);
                }
            }
        }
    }

    private static void Run(FlowDefinition flow, SObject record, SObject old, int index, string operation, bool before, global::System.Collections.Generic.List<FlowExecution.Member> batch = null)
    {
        if (IsRunning(flow, record)) return;
        SObject current;
        if (operation == "delete")
        {
            current = Clone(old ?? FlowValues.Find(record.Id) ?? record);
        }
        else if (before)
        {
            current = operation == "update" && old != null ? Clone(old) : SchemaCatalog.NewSObject(record.ApiName);
            foreach (var pair in record.getPopulatedFieldsAsMap())
            {
                current.put(pair.Key, pair.Value);
            }

            if (operation == "insert" && current.get("OwnerId") == null && FormulaRuntime.FlowField(record.ApiName, "OwnerId") != null)
            {
                current.put("OwnerId", UserInfo.getUserId());
            }
        }
        else
        {
            current = Clone(FlowValues.Find(record.Id) ?? record);
        }

        var execution = new FlowExecution(flow, 0);
        execution.SetTrigger(current, operation == "update" ? Clone(old) : null, operation == "insert", flow.TriggerType == "RecordBeforeSave");
        try
        {
            if (!execution.MeetsEntryCriteria())
            {
                return;
            }

            if (flow.IsProcess)
            {
                RunProcess(flow, execution, current, old, operation);
                return;
            }

            if (batch != null)
            {
                batch.Add(new FlowExecution.Member { Execution = execution, Record = record, Guard = action => Guard(flow, record, index, operation, action) });
                return;
            }

            var snapshot = Clone(current);
            RunOnce(flow, execution, record);
            if (flow.TriggerType == "RecordBeforeSave")
            {
                foreach (var pair in current.getPopulatedFieldsAsMap())
                {
                    if (!snapshot.isSet(pair.Key) || !Same(snapshot.GetStoredField(pair.Key), pair.Value, false))
                    {
                        record.put(pair.Key, pair.Value);
                    }
                }
            }
        }
        catch (FlowCustomError error)
        {
            throw Failure(operation, index, record.Id, StatusCode.FIELD_CUSTOM_VALIDATION_EXCEPTION, error.Message, error.Field);
        }
        catch (global::System.Exception error) when (error is not (LimitException or AssertException))
        {
            throw Failure(operation, index, record.Id, "CANNOT_EXECUTE_FLOW_TRIGGER",
                "We can't save this record because the \"" + flow.Label + "\" process failed. Give your Salesforce admin these details. " + error.Message);
        }
    }

    private static DmlException Failure(string operation, int index, ID id, string code, string message, string field = null)
    {
        var error = new Database.Error { statusCode = code, message = message };
        if (field != null) error.AddField(field);
        var key = id?.ToString();
        var exception = new DmlException(char.ToUpperInvariant(operation[0]) + operation.Substring(1) + " failed. First exception on row " + index +
            (key == null ? "" : " with id " + key) + "; first error: " + code + ", " + message + ": [" + field + "]");
        exception.AddDmlError(index, key, error);
        return exception;
    }
}

internal sealed class FlowCustomError : FlowException
{
    public string Field { get; }
    public FlowCustomError(string message, string field) : base(message) { Field = field; }
}
