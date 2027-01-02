using System.Xml.Linq;
using static Apex.System.FlowValues;
using Members = System.Collections.Generic.List<Apex.System.FlowExecution.Member>;

namespace Apex.System;

public static partial class Wide8ACompat
{
    public const int FirstSavedId = 500000000;

    internal static string FlowName(string namespaceName, string name)
    {
        if (name == null) throw new NullPointerException("Argument flowName cannot be null");
        if (FlowRuntime.Find(name) != null) return name;
        throw new TypeException(("Invalid type: " + (string.IsNullOrEmpty(namespaceName) ? name : namespaceName + "." + name)).TrimEnd());
    }

    // Standard lookups that the platform empties when their parent is deleted.
    private static readonly Dictionary<string, string[]> StandardClears = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ContactPointAddress"] = new[] { "ContactPointPhoneId" }
    };

    internal static string[] ClearedLookups(string name) => StandardClears.TryGetValue(name, out var fields) ? fields : Array.Empty<string>();

    // Standard events validate their payload outside the custom field checks.
    internal static void CheckStandardEvent(SObject record, List<Database.Error> errors)
    {
        if (errors.Count > 0 || !string.Equals(record.ApiName, "FlowOrchestrationEvent", StringComparison.OrdinalIgnoreCase)) return;
        if (!string.IsNullOrWhiteSpace(record.GetStoredField("OrchestrationInstanceId") as string)) return;
        errors.add(new Database.Error
        {
            statusCode = StatusCode.REQUIRED_FIELD_MISSING,
            message = "Orchestrator Event: Required event payload key or value missing: orchestrationInstanceId"
        });
    }
}

internal sealed class FlowWrite
{
    public readonly string Operation;
    public readonly List<SObject> Records;
    public readonly Action Done;

    public FlowWrite(string operation, List<SObject> records, Action done)
    {
        Operation = operation;
        Records = records;
        Done = done;
    }

    public static void Perform(string operation, List<SObject> records) => StandardRecordDefaults.Lenient(() =>
    {
        switch (operation)
        {
            case "insert": Database.insert(records); break;
            case "update": Database.update(records); break;
            default: Database.delete(records); break;
        }
    });
}

public static partial class EventBusRuntime
{
    // The list form of publishWithAccessLevel always counts against the DML limits.
    internal static List<Database.SaveResult> PublishAsDml(List<SObject> events)
    {
        var outer = countAsDml;
        countAsDml = true;
        try { return Publish(events ?? new List<SObject>()); }
        finally { countAsDml = outer; }
    }

    private static bool countAsDml;
}

public static partial class FlowRuntime
{
    private static readonly global::System.Collections.Generic.List<FlowExecution> Paused = new();

    internal static void ResetWaits() => Paused.Clear();

    internal static void Pause(FlowExecution execution) => Paused.Add(execution);

    private static void ResumeWaits(SObject[] events)
    {
        if (Paused.Count == 0) return;
        foreach (var item in events)
        {
            foreach (var execution in Paused.ToArray())
            {
                if (!Paused.Contains(execution)) continue;
                try
                {
                    execution.Resume(item, () => Paused.Remove(execution));
                }
                catch (global::System.Exception error) when (error is not (LimitException or AssertException))
                {
                    Paused.Remove(execution);
                    throw Failure("insert", 0, null, "CANNOT_EXECUTE_FLOW_TRIGGER",
                        "The \"" + execution.Label + "\" process failed. Give your Salesforce admin these details. " + error.Message);
                }
            }
        }
    }

    private static readonly Dictionary<(string, string), int> ProcessRuns = new();

    // A process that updates its own record runs again only when it allows recursion, up to five times.
    private static void RunProcess(FlowDefinition flow, FlowExecution execution, SObject current, SObject old, string operation)
    {
        var key = (flow.Name, current.Id.ToString());
        var runs = ProcessRuns.GetValueOrDefault(key);
        if (runs > 0 && (!flow.ProcessRecursive || runs > 5)) return;
        execution.SetProcess(current, operation == "update" ? Clone(old) : null);
        ProcessRuns[key] = runs + 1;
        try { execution.Run(); }
        finally
        {
            if (runs == 0) ProcessRuns.Remove(key);
            else ProcessRuns[key] = runs;
        }
    }

    private static void Guard(FlowDefinition flow, SObject record, int index, string operation, Action action)
    {
        try
        {
            action();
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

    private static void RunBulk(FlowDefinition flow, Members batch)
    {
        if (batch.Count == 1)
        {
            batch[0].Guard(() => RunOnce(flow, batch[0].Execution, batch[0].Record));
            return;
        }

        var keys = batch.Select(m => (flow.Name, m.Record.Id.ToString())).ToArray();
        foreach (var key in keys) RunningFlows.Add(key);
        try { FlowExecution.RunBulk(batch); }
        finally { foreach (var key in keys) RunningFlows.Remove(key); }
    }
}

internal sealed partial class FlowExecution
{
    private int executed;
    private global::System.Collections.Generic.List<FlowWrite> deferred;
    private XElement[] waiting;

    internal string Label => flow.Label;

    internal void SetProcess(SObject current, SObject prior)
    {
        values[flow.ProcessCurrent] = Clone(current);
        values[flow.ProcessPrior] = prior;
    }

    // Later actions of a process see the fields earlier actions saved.
    private void RefreshProcess()
    {
        if (values.GetValueOrDefault(flow.ProcessCurrent) is SObject current && FlowValues.Find(current.Id) is { } saved)
            values[flow.ProcessCurrent] = Clone(saved);
    }

    // ---- Bulk execution ----

    internal sealed class Member
    {
        public FlowExecution Execution;
        public SObject Record;
        public Action<Action> Guard;
        public XElement At;
    }

    private static bool Bulkable(string kind, XElement node) => kind switch
    {
        "recordCreates" or "recordUpdates" or "recordDeletes" => true,
        "actionCalls" => string.Equals(node.Str("actionType"), "apex", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    private static void Step(Member member, string next) => member.Guard(() => member.At = member.Execution.Advance(next, true));

    private static void Finish(Member member, XElement node, Action body)
    {
        string next = null;
        member.Guard(() => next = member.Execution.Attempt(node, body));
        Step(member, next);
    }

    private string Attempt(XElement node, Action body)
    {
        try
        {
            body();
            return node.Next();
        }
        catch (global::System.Exception error) when (error is not (LimitException or AssertException))
        {
            return Fault(node, error);
        }
    }

    private string Fault(XElement node, global::System.Exception error)
    {
        faultMessage = error.Message;
        var next = node.Next("faultConnector");
        if (!string.IsNullOrEmpty(next)) return next;
        if (error is FlowException) global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
        throw new FlowException("An unhandled fault has occurred in this flow. " + error.Message, error);
    }

    // Interviews started by one DML statement share each Apex action and DML element they reach together.
    internal static void RunBulk(Members batch)
    {
        foreach (var member in batch) Step(member, member.Execution.flow.StartElement);
        while (batch.FirstOrDefault(m => m.At != null)?.At is { } node)
        {
            var group = batch.Where(m => m.At == node).ToList();
            foreach (var member in group) member.Execution.executed++;
            if (group.Count == 1) Finish(group[0], node, () => group[0].Execution.Execute(node.Name.LocalName, node));
            else if (node.Name.LocalName == "actionCalls") BulkAction(group, node);
            else BulkWrite(group, node);
        }
    }

    private static void BulkAction(Members group, XElement node)
    {
        global::System.Reflection.MethodInfo method = null;
        var ready = new Members();
        var inputs = new List<object>();
        foreach (var member in group)
        {
            string next = null;
            var failed = false;
            member.Guard(() => next = member.Execution.Attempt(node, () =>
            {
                failed = true;
                method ??= Invocable(node.Str("actionName"));
                if (method.GetParameters().Length > 0) inputs.Add(member.Execution.ActionInput(method, node));
                failed = false;
            }));
            if (failed) Step(member, next);
            else ready.Add(member);
        }

        if (ready.Count == 0) return;
        object result = null;
        global::System.Exception failure = null;
        try
        {
            var parameters = method.GetParameters();
            var arguments = new object[parameters.Length];
            if (parameters.Length > 0) arguments[0] = ToClr(inputs, parameters[0].ParameterType);
            result = Invoke(method, arguments);
        }
        catch (global::System.Exception error) when (error is not (LimitException or AssertException))
        {
            failure = error;
        }

        for (var i = 0; i < ready.Count; i++)
        {
            var index = i;
            var execution = ready[i].Execution;
            Finish(ready[i], node, () =>
            {
                if (failure != null) global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
                execution.ActionOutput(method, node, result is IList results && index < results.Count ? FromClr(results[index]) : null);
            });
        }
    }

    private static void BulkWrite(Members group, XElement node)
    {
        var kind = node.Name.LocalName;
        var ready = new global::System.Collections.Generic.List<(Member Member, global::System.Collections.Generic.List<FlowWrite> Writes)>();
        foreach (var member in group)
        {
            var execution = member.Execution;
            var writes = execution.deferred = new();
            string next = null;
            var failed = true;
            try
            {
                member.Guard(() => next = execution.Attempt(node, () =>
                {
                    execution.Execute(kind, node);
                    failed = false;
                }));
            }
            finally
            {
                execution.deferred = null;
            }

            if (failed) Step(member, next);
            else ready.Add((member, writes));
        }

        var all = ready.SelectMany(r => r.Writes).ToArray();
        if (all.Length == 0)
        {
            foreach (var (member, _) in ready) Step(member, node.Next());
            return;
        }

        var operation = all[0].Operation;
        var records = new List<SObject>(all.SelectMany(w => w.Records));
        var distinct = operation == "insert" || records.Select(r => r.Id?.ToString()).Distinct().Count() == records.Count;
        var shared = distinct && all.All(w => w.Operation == operation) &&
            records.Select(r => r.ApiName).Distinct(StringComparer.OrdinalIgnoreCase).Count() == 1;
        if (shared)
        {
            var savepoint = LocalDatabase.SetSavepointHandler?.Invoke();
            try
            {
                FlowWrite.Perform(operation, records);
            }
            catch (global::System.Exception error) when (error is not (LimitException or AssertException))
            {
                // Retry one by one so the failure lands on the interview that caused it.
                if (savepoint != null) LocalDatabase.RollbackHandler?.Invoke(savepoint);
                if (operation == "insert") foreach (var record in records) record.Id = null;
                shared = false;
            }
        }

        foreach (var (member, writes) in ready)
        {
            Finish(member, node, () =>
            {
                foreach (var write in writes)
                {
                    if (!shared) FlowWrite.Perform(write.Operation, write.Records);
                    write.Done?.Invoke();
                }
            });
        }
    }

    // ---- Waits ----

    private bool Holds(XElement element, string conditions = "conditions", string logic = "conditionLogic")
    {
        var all = element.All(conditions).ToArray();
        return Logic(element.Str(logic), all.Length, i => Condition(all[i]));
    }

    // The interview pauses until one of its platform events arrives.
    private string Wait(XElement node)
    {
        var open = node.All("waitEvents").Where(e => Holds(e)).ToArray();
        if (open.Length == 0) return node.Next("defaultConnector");
        if (nesting == 0 && open.Any(e => EventBusRuntime.IsEvent(e.Str("eventType"))))
        {
            waiting = open;
            FlowRuntime.Pause(this);
        }

        return null;
    }

    internal void Resume(SObject item, Action leave)
    {
        var match = waiting?.FirstOrDefault(e => string.Equals(e.Str("eventType"), item.ApiName, StringComparison.OrdinalIgnoreCase) &&
            e.All("inputParameters").All(input => Same(ReadField(item, input.Str("name")), Value(input.Child("value")), true)));
        if (match == null) return;
        leave();
        waiting = null;
        foreach (var output in match.All("outputParameters"))
        {
            var name = output.Str("name");
            Store(output.Str("assignToReference"), string.Equals(name, item.ApiName, StringComparison.OrdinalIgnoreCase) ? Clone(item) : ReadField(item, name));
        }

        Advance(match.Next(), false);
    }

    // ---- Collection filters and sorts ----

    private void ProcessCollection(XElement node)
    {
        var name = node.Str("name");
        var source = node.Str("collectionReference");
        var items = (Resolve(source) as IList)?.Cast<object>().ToArray() ?? Array.Empty<object>();
        switch (node.Str("collectionProcessorType"))
        {
            case "FilterCollectionProcessor":
                var current = node.Str("assignNextValueToReference") ?? "currentItem_" + name;
                var formula = node.Child("formula")?.Value;
                var kept = new List<object>();
                foreach (var item in items)
                {
                    values[current] = item;
                    if (string.IsNullOrWhiteSpace(formula) ? Holds(node) : Bool(Formula(formula, DisplayType.BOOLEAN, null))) kept.Add(item);
                }

                values.Remove(current);
                Store(node.Str("outputSObject") ?? name, kept);
                break;
            case "SortCollectionProcessor":
                var options = node.All("sortOptions").ToArray();
                var sorted = items.ToList();
                var comparer = Comparer<object>.Create((a, b) =>
                {
                    foreach (var option in options)
                    {
                        var field = option.Str("sortField");
                        var left = string.IsNullOrEmpty(field) ? a : a is SObject x ? ReadField(x, field) : a == null ? null : GetMember(a, field);
                        var right = string.IsNullOrEmpty(field) ? b : b is SObject y ? ReadField(y, field) : b == null ? null : GetMember(b, field);
                        int order;
                        if (left == null || right == null)
                        {
                            order = left == null ? (right == null ? 0 : -1) : 1;
                            if (!option.Flag("doesPutEmptyStringAndNullFirst")) order = -order;
                        }
                        else
                        {
                            order = Compare(left, right, true);
                            if (string.Equals(option.Str("sortOrder"), "Desc", StringComparison.OrdinalIgnoreCase)) order = -order;
                        }

                        if (order != 0) return order;
                    }

                    return 0;
                });
                IEnumerable<object> result = sorted.OrderBy(i => i, comparer);
                if (node.Int("limit") is > 0 and var limit) result = result.Take(limit);
                Store(source, new List<object>(result));
                break;
            default:
                throw new FlowException("The collection processor type " + node.Str("collectionProcessorType") + " isn't supported (" + name + ").");
        }
    }

    // ---- Orchestrations ----

    // Background steps run in order; a stage with an interactive step stays open.
    private string RunStage(XElement node)
    {
        var open = false;
        foreach (var step in node.All("stageSteps"))
        {
            if (!Holds(step, "entryConditions", "entryConditionLogic")) continue;
            if (step.Str("actionType") != "stepBackground")
            {
                open = true;
                continue;
            }

            var name = step.Str("actionName");
            var definition = FlowRuntime.Find(name) ?? throw new FlowException("The flow " + name + " doesn't exist.");
            var child = new FlowExecution(definition, nesting + 1);
            foreach (var input in step.All("inputParameters")) child.SetInput(input.Str("name"), Value(input.Child("value")));
            using (step.Flag("runAsUser") ? SecurityRuntime.RunAsFlowUser(Text(Value(step.Child("assignees").Child("assignee")))) : null)
            {
                child.Run();
            }

            var outputs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            foreach (var variable in definition.Variables.Values.Where(v => v.IsOutput)) outputs[variable.Name] = child.values[variable.Name];
            values[step.Str("name")] = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase) { ["Outputs"] = outputs, ["Status"] = "Completed" };
        }

        return open ? null : node.Next();
    }
}

public static partial class SecurityRuntime
{
    internal static IDisposable RunAsFlowUser(string username)
    {
        if (string.IsNullOrEmpty(username) || string.Equals(username, UserInfo.getUserName(), StringComparison.OrdinalIgnoreCase)) return null;
        var user = (LocalDatabase.AllHandler?.Invoke("User") ?? Enumerable.Empty<SObject>())
            .FirstOrDefault(u => u != null && string.Equals(u.Peek("Username") as string, username, StringComparison.OrdinalIgnoreCase));
        if (user == null) return null;
        var previous = current;
        var zone = UserClock.Zone;
        current = user.Id == DefaultUserId ? null : user;
        UserClock.Use(IsAutomatedProcess ? null : UserText("TimeZoneSidKey", null));
        return new Scope(() => { current = previous; UserClock.Zone = zone; });
    }
}

internal sealed partial class FlowDefinition
{
    // Process Builder processes describe their trigger in processMetadataValues.
    public string ProcessCurrent;
    public string ProcessPrior;
    public bool ProcessRecursive;
    public bool IsProcess => ProcessCurrent != null;

    internal void ReadProcess(XElement root)
    {
        if (ProcessType != "Workflow" || Start != null) return;
        string Meta(string name) => root.All("processMetadataValues").FirstOrDefault(m => m.Str("name") == name)?.Child("value")?.Value.Trim();
        var target = Meta("ObjectType");
        var kind = Meta("TriggerType") switch { "onCreateOnly" => "Create", "onAllChanges" => "CreateAndUpdate", _ => null };
        if (target == null || kind == null) return;
        ProcessCurrent = Meta("ObjectVariable") ?? "myVariable_current";
        ProcessPrior = Meta("OldObjectVariable") ?? "myVariable_old";
        ProcessRecursive = Meta("RecursiveCountVariable") != null;
        Start = new XElement("start", new XElement("object", target), new XElement("triggerType", "RecordAfterSave"), new XElement("recordTriggerType", kind));
    }
}

// An explicit hashCode() on a collection reflects the contents of its records.
public static partial class Wide8ACompat
{
    internal static int ContentHash(object value)
    {
        if (Wide15ADecimal.ShiftOf(value) is var shift and > 0) return Wide21CCompat.ElementHash(decimal.Truncate((decimal)ApexBoxing.Unbox(value) / (decimal)global::System.Math.Pow(10, shift)) + 0m, -shift);
        value = ApexBoxing.Unbox(value);
        return value switch
        {
            SObject record => record.ContentHash(),
            IApexCollection collection => collection.hashCode(),
            _ => Wide21CCompat.ElementHash(value)
        };
    }
}

public partial class List<T>
{
    public int hashCode()
    {
        var hash = 1;
        foreach (var item in this) hash = unchecked((31 * hash) + Wide8ACompat.ContentHash(item));
        return hash;
    }
}

public partial class Set<T>
{
    public int hashCode()
    {
        var hash = 1;
        foreach (var item in this) hash = unchecked(hash + Wide8ACompat.ContentHash(item));
        return hash;
    }
}

public partial class Map<TKey, TValue>
{
    public int hashCode()
    {
        var hash = 1;
        foreach (var pair in Entries()) hash = unchecked(hash + (Wide8ACompat.ContentHash(pair.Key) ^ Wide8ACompat.ContentHash(pair.Value)));
        return hash;
    }
}
