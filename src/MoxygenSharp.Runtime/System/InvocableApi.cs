using System.Reflection;
using ClrType = System.Type;

namespace Apex.System;

public static class VisualEditor
{
    public abstract class DynamicPicklist
    {
        public abstract DataRow getDefaultValue();
        public abstract DynamicPickListRows getValues();
        public virtual ApexBoolean isValid(object attributeValue) => true;
    }

    public class DesignTimePageContext
    {
        public string entityName { get; set; }
        public string pageType { get; set; }
    }

    public class DataRow : Comparable
    {
        private readonly string label;
        private readonly object value;
        private readonly bool selected;
        public DataRow(string label, object value) : this(label, value, false) { }
        public DataRow(string label, object value, bool selected) { this.label = label; this.value = ApexBoxing.Unbox(value); this.selected = selected; }
        public string getLabel() => label;
        public object getValue() => value;
        public bool isSelected() => selected;
        public int compareTo(object other) => string.CompareOrdinal(label, ((DataRow)other).label);
    }

    public class DynamicPickListRows
    {
        private readonly List<DataRow> rows = new();
        private bool sorted;
        public DynamicPickListRows() { }
        public DynamicPickListRows(List<DataRow> rows) : this(rows, false) { }
        public DynamicPickListRows(List<DataRow> rows, bool containsAllRows) { if (rows != null) this.rows.AddRange(rows); }
        public void addRow(DataRow row) => rows.Add(row);
        public void addAllRows(List<DataRow> more) => rows.AddRange(more);
        public DataRow get(int index) => rows[index];
        public List<DataRow> getDataRows() => rows;
        public int size() => rows.Count;
        public bool containsAllRows() => true;
        public void sort() { rows.Sort((a, b) => a.compareTo(b)); sorted = true; }
        public bool isSorted() => sorted;
    }
}

public static class Invocable
{
    public class Action
    {
        public string type { get; set; }
        public string name { get; set; }
        public string version { get; set; }
        private bool standard;
        private string namespaceName;
        private List<Map<string, object>> invocations = new();

        public Action() { }

        private static Action Create(string type, string name, string version, bool standard)
        {
            if (string.IsNullOrWhiteSpace(type) || string.IsNullOrWhiteSpace(name)) throw new IllegalArgumentException("Action type and name are required.");
            return new Action { type = type, name = name, version = version, standard = standard };
        }

        public static Action createCustomAction(string type, string name) => Create(type, name, null, false);
        public static Action createCustomAction(string type, string namespaceName, string name) => createCustomAction(type, namespaceName, name, null);
        public static Action createCustomAction(string type, string namespaceName, string name, string version) { var a = Create(type, name, version, false); a.namespaceName = namespaceName; return a; }
        public static Action createStandardAction(string type) => Create(type, type, null, true);

        public string getName() => standard ? null : name;
        public string getNamespace() => namespaceName;
        public bool isStandard() => standard;

        public string MxName() => getName();
        public string getType() => type;
        public string getVersion() => version;
        public bool isStandardAction() => standard;

        public Action setInvocationParameter(string parameterName, object parameterValue)
        {
            if (invocations.Count == 0) invocations.Add(new Map<string, object>());
            invocations[^1].put(parameterName, parameterValue);
            return this;
        }

        public Action addInvocation() { invocations.Add(new Map<string, object>()); return this; }
        public Action clearInvocations() { invocations = new(); return this; }
        public List<Map<string, object>> getInvocations() => invocations;

        public Action setInvocations(List<Map<string, object>> list)
        {
            invocations = new List<Map<string, object>>((list ?? new()).Select(m => m?.clone() ?? new Map<string, object>()));
            return this;
        }

        public List<Result> invoke()
        {
            var inputs = invocations.Count == 0 ? new List<Map<string, object>> { new() } : invocations;
            if (!standard && string.Equals(type, "flow", StringComparison.OrdinalIgnoreCase)) return new(inputs.Select(RunFlow));
            if (!standard && string.Equals(type, "apex", StringComparison.OrdinalIgnoreCase)) return RunApex(inputs);
            return new(inputs.Select(_ => Fail("MISSING_RECORD", "Action name not found: " + name)));
        }

        private Result Ok(Map<string, object> outputs) => new() { action = this, success = true, outputParameters = outputs };
        private Result Fail(string code, string message) => new() { action = this, success = false, errors = new List<Error> { new() { code = code, message = message } } };

        private Result RunFlow(Map<string, object> input)
        {
            var flow = FlowRuntime.Find(name);
            if (flow == null) return Fail("MISSING_RECORD", "Action name not found: " + name);
            try
            {
                return Request.Within(Quiddity.INVOCABLE_ACTION, () =>
                {
                    var interview = Flow.Interview.createInterview(flow.Name, input);
                    interview.start();
                    var outputs = new Map<string, object>();
                    foreach (var v in flow.Variables.Values.Where(v => v.IsOutput)) outputs.put(v.Name, interview.getVariableValue(v.Name));
                    outputs.put("Flow__InterviewStatus", "Finished");
                    outputs.put("Flow__InterviewGuid", Guid.NewGuid().ToString());
                    return Ok(outputs);
                });
            }
            catch (global::System.Exception error) when (error is not LimitException)
            {
                return Fail("UNKNOWN_EXCEPTION", error.Message);
            }
        }

        private static bool Simple(ClrType t)
        {
            t = Nullable.GetUnderlyingType(t) ?? t;
            return t.IsPrimitive || t.IsEnum || t == typeof(string) || t == typeof(decimal) || t == typeof(object) ||
                typeof(SObject).IsAssignableFrom(t) || t.Assembly == typeof(Action).Assembly;
        }

        private List<Result> RunApex(List<Map<string, object>> inputs)
        {
            var method = Type.forName(name)?.clr()?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.IsDefined(typeof(Apex.ApexSharp.ApexAttributes.InvocableMethodAttribute), false));
            if (method == null) return new(inputs.Select(_ => Fail("MISSING_RECORD", "Action name not found: " + name)));
            try
            {
                var parameters = method.GetParameters();
                var args = new object[parameters.Length];
                if (parameters.Length > 0)
                {
                    var element = FlowValues.ElementType(parameters[0].ParameterType) ?? throw new IllegalArgumentException("@InvocableMethod requires a list parameter.");
                    var list = new List<object>();
                    foreach (var input in inputs)
                    {
                        if (Simple(element)) { list.Add(input.Values.FirstOrDefault()); continue; }
                        var item = Activator.CreateInstance(element, true);
                        foreach (var pair in input) FlowValues.SetMember(item, pair.Key, pair.Value);
                        list.Add(item);
                    }

                    args[0] = FlowValues.ToClr(list, parameters[0].ParameterType);
                }

                var returned = Request.Within(Quiddity.INVOCABLE_ACTION, () => method.Invoke(null, args)) as IList;
                var outputType = FlowValues.ElementType(method.ReturnType);
                var results = new List<Result>();
                for (var i = 0; i < inputs.Count; i++)
                {
                    var outputs = new Map<string, object>();
                    var value = returned != null && i < returned.Count ? returned[i] : null;
                    if (outputType != null && Simple(outputType)) outputs.put("output", value);
                    else if (value != null)
                    {
                        foreach (var f in outputType.GetFields(FlowValues.Members)) outputs.put(f.Name, f.GetValue(value));
                        foreach (var p in outputType.GetProperties(FlowValues.Members)) outputs.put(p.Name, p.GetValue(value));
                    }

                    results.Add(Ok(outputs));
                }

                return results;
            }
            catch (global::System.Exception error) when (error is not LimitException)
            {
                var message = (error as TargetInvocationException)?.InnerException?.Message ?? error.Message;
                return new(inputs.Select(_ => Fail("UNKNOWN_EXCEPTION", message)));
            }
        }

        public class Result
        {
            public Action action { get; set; }
            public bool success { get; set; }
            public List<Error> errors { get; set; } = new();
            public Map<string, object> outputParameters { get; set; } = new();
            public Action getAction() => action;
            public bool isSuccess() => success;
            public List<Error> getErrors() => errors ??= new();
            public Map<string, object> getOutputParameters() => outputParameters ??= new();
        }

        public class Error
        {
            public string code { get; set; }
            public string message { get; set; }
            public string getCode() => code;
            public string getMessage() => message;
        }
    }
}
