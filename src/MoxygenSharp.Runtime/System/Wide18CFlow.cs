using System.Globalization;
using System.Reflection;
using ClrType = System.Type;

namespace Apex.System;

public static class Wide18CFlow
{
    private static readonly HashSet<string> RequiredInputs = new(StringComparer.OrdinalIgnoreCase);

    // @InvocableVariable(required=true) fields, keyed "Outer.Inner.field".
    public static void Require(string path) => RequiredInputs.Add(path);

    internal static bool IsRequired(ClrType type, string field) =>
        RequiredInputs.Count > 0 && RequiredInputs.Contains((type.DeclaringType == null ? type.Name : type.DeclaringType.Name + "." + type.Name) + "." + field);

    internal static string FlowName(string namespaceName, string name)
    {
        var found = Wide8ACompat.FlowName(namespaceName, name);
        if (string.IsNullOrEmpty(namespaceName) || ProjectNamespace.Prefix != null || found.Contains("__")) return found;
        throw new TypeException("Invalid type: " + namespaceName + "." + name);
    }

    internal static string ApexError(global::System.Exception e) => "An Apex error occurred: " + (e is Exception a ? a.getTypeName() : "System.Exception") + ": " + e.Message;

    internal static string DmlCode(global::System.Exception e)
    {
        try { return e is DmlException d && d.getNumDml() > 0 ? d.getDmlType(0) : null; }
        catch (global::System.Exception) { return null; }
    }

    internal static string Text(object v) => v == null ? "null" : ApexInstanceOf.Text(v);

    internal static string TypeName(ClrType t)
    {
        t = ApexBoxing.Underlying(t) ?? Nullable.GetUnderlyingType(t) ?? t;
        if (t == typeof(int)) return "Integer";
        if (t == typeof(long)) return "Long";
        if (t == typeof(bool)) return "Boolean";
        if (t == typeof(ID)) return "Id";
        return t.Name;
    }
}

internal sealed partial class FlowExecution
{
    // Interviews started from Apex ignore inputs the flow does not accept.
    internal void ApplyInputs(Map<string, object> inputs)
    {
        foreach (var input in inputs)
        {
            if (input.Key == null || !flow.Variables.TryGetValue(input.Key, out var v) || !v.IsInput || v.Name != input.Key) continue;
            var value = ApexBoxing.Unbox(input.Value);
            if (v.IsCollection && value is IApexCollection and IEnumerable and not IList && value is not IDictionary) value = new List<object>(((IEnumerable)value).Cast<object>());
            try
            {
                foreach (var item in value is IList list && v.IsCollection ? list.Cast<object>() : new[] { value }) CheckInput(v, ApexBoxing.Unbox(item));
                values[v.Name] = ForVariable(v, value);
            }
            catch (global::System.Exception e) when (e is not LimitException)
            {
                throw new FlowException($"Unable to set value for variable '{v.Name}'. Flow encountered an error when processing and converting between data types. Please check the flow and ensure all data types are matched correctly.");
            }
        }
    }

    private static void CheckInput(FlowVariable v, object value)
    {
        if (value == null || v.DataType == "Apex") return;
        if (v.DataType == "SObject") { if (value is not SObject) throw new FormatException(); return; }
        var type = FlowValues.Display(v.DataType);
        if (type == DisplayType.STRING || type is DisplayType.PICKLIST or DisplayType.MULTIPICKLIST) return;
        if (value is SObject) throw new FormatException();
        if (value is string s && !string.IsNullOrWhiteSpace(s))
        {
            if (type == DisplayType.BOOLEAN && !bool.TryParse(s.Trim(), out _)) throw new FormatException();
            if (type == DisplayType.DATE && !DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.None, out _)) throw new FormatException();
        }
    }

    internal object ReadOutput(string name) =>
        name != null && flow.Variables.TryGetValue(name, out var v) && v.IsOutput ? GetOutput(name) : null;

    private FlowException Fault(string kind, global::System.Exception error)
    {
        if (!triggered && nesting == 0)
        {
            var verb = kind switch { "recordCreates" => "create", "recordUpdates" => "update", "recordDeletes" => "delete", _ => null };
            if (verb != null && Wide18CFlow.DmlCode(error) is { } code)
                return new FlowException($"This error occurred when the flow tried to {verb} records: {code}: {((DmlException)error).getDmlMessage(0)}. You can look up ExceptionCode values in the SOAP API Developer Guide.", error);
            if (kind == "actionCalls" && error is Exception) return new FlowException(Wide18CFlow.ApexError(error), error);
        }
        return new FlowException("An unhandled fault has occurred in this flow. " + error.Message, error);
    }
}

public static partial class Invocable
{
    public partial class Action
    {
        private static string N(object v) => Wide18CFlow.Text(v);

        public override string ToString() =>
            $"Action:[apiVersion=null, invocations={invocations}, invokeFromLightningComponent=false, name={N(getName())}, namespace={N(namespaceName)}, type={N(type)}, version={N(version)}]";

        private List<Result> Dispatch(List<Map<string, object>> inputs)
        {
            if (type == null) throw new NullPointerException($"Specify a type for the {name ?? "unknown"} custom invocable action.");
            if (name == null) throw new NullPointerException($"Specify a name for the {type} custom invocable action type.");
            if (standard && type == "chatterPost") return new(inputs.Select(Post));
            if (!standard && string.Equals(type, "flow", StringComparison.OrdinalIgnoreCase)) return new(inputs.Select(RunChecked));
            if (!standard && string.Equals(type, "apex", StringComparison.OrdinalIgnoreCase)) return RunCheckedApex(inputs);
            return new(inputs.Select(_ => Fail("MISSING_RECORD", "Action name not found: " + name)));
        }

        private Result Post(Map<string, object> input)
        {
            var missing = new[] { "text", "subjectNameOrId" }.Where(k => input.get(k) == null).ToArray();
            if (missing.Length > 0)
                return new Result { action = this, success = false, errors = new List<Error>(missing.Select(k => new Error { code = "REQUIRED_FIELD_MISSING", message = "Missing required input parameter: " + k })) };
            var subject = Convert.ToString(ApexBoxing.Unbox(input.get("subjectNameOrId")));
            ID parent = null;
            if (subject.Equals("me", StringComparison.OrdinalIgnoreCase)) parent = UserInfo.getUserId();
            else
            {
                try { parent = ID.valueOf(subject); }
                catch (global::System.Exception) { }
                if (parent != null && parent != UserInfo.getUserId() && CorpusApiRuntime.Stored(parent) == null) parent = null;
                parent ??= CorpusApiRuntime.All("User").FirstOrDefault(u => string.Equals(u.GetStoredField("Username") as string, subject, StringComparison.OrdinalIgnoreCase))?.Id;
            }
            if (parent == null) return Fail("UNKNOWN_EXCEPTION", "Verify the combination of your \"Target Name Or ID\" and \"Target Type\" fields to make sure you provide a valid user, Chatter group, or record to post to.");
            var post = SchemaCatalog.NewSObject("FeedItem");
            post.put("ParentId", parent);
            post.put("Body", Convert.ToString(ApexBoxing.Unbox(input.get("text"))));
            var saved = Database.insert(post, false);
            if (!saved.isSuccess()) return Fail(saved.getErrors()[0].statusCode, saved.getErrors()[0].message);
            var outputs = new Map<string, object>();
            outputs.put("feedItemId", saved.getId().ToString());
            return Ok(outputs);
        }

        private Result RunChecked(Map<string, object> input)
        {
            var flow = FlowRuntime.Find(name);
            if (flow == null) return Fail("MISSING_RECORD", "Action name not found: " + name);
            foreach (var pair in input)
            {
                if (pair.Key == null || !flow.Variables.TryGetValue(pair.Key, out var v) || !v.IsInput)
                    return Fail("INVALID_INPUT", $"The flow doesn't have a variable with the name \"{pair.Key}\", or the variable isn't available for input.");
                if (!v.IsCollection && v.DataType is "Number" or "Currency" && ApexBoxing.Unbox(pair.Value) is string)
                    return Fail("INVALID_INPUT", $"The input parameter \"{pair.Key}\" can't accept values of type String.");
            }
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
                var failed = Fail(Wide18CFlow.DmlCode(error.InnerException) ?? "UNKNOWN_EXCEPTION", error.Message);
                failed.outputParameters.put("Flow__InterviewStatus", "Error");
                failed.outputParameters.put("Flow__InterviewGuid", Guid.NewGuid().ToString());
                return failed;
            }
        }

        private static bool Declared(MemberInfo m) => m.IsDefined(typeof(Apex.ApexSharp.ApexAttributes.InvocableVariableAttribute), true);

        private static bool Annotated(ClrType t) => t.GetMembers(FlowValues.Members).Any(Declared);

        private List<Result> RunCheckedApex(List<Map<string, object>> inputs)
        {
            var method = Type.forName(name)?.clr()?.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.IsDefined(typeof(Apex.ApexSharp.ApexAttributes.InvocableMethodAttribute), false));
            if (method == null) return new(inputs.Select(_ => Fail("MISSING_RECORD", "Action name not found: " + name)));
            var parameters = method.GetParameters();
            var element = parameters.Length > 0 ? FlowValues.ElementType(parameters[0].ParameterType) : null;
            if (element == null) return RunApex(inputs);
            var results = new Result[inputs.Count];
            var accepted = new List<Map<string, object>>();
            for (var i = 0; i < inputs.Count; i++)
            {
                results[i] = CheckApex(parameters[0], element, inputs[i]);
                if (results[i] == null) accepted.Add(inputs[i]);
            }
            if (accepted.Count == 0) return new(results);
            var done = RunApex(accepted);
            if (done.Count != accepted.Count) return done;
            var next = 0;
            return new(results.Select(r => r ?? done[next++]));
        }

        private Result CheckApex(ParameterInfo parameter, ClrType element, Map<string, object> input)
        {
            if (Simple(element))
            {
                foreach (var pair in input)
                {
                    // "input" is the name older API versions used.
                    if (!string.Equals(pair.Key, parameter.Name, StringComparison.OrdinalIgnoreCase) && !string.Equals(pair.Key, "input", StringComparison.OrdinalIgnoreCase))
                        return Fail("INVALID_INPUT", $"An invalid input parameter was specified for Apex action {name}: {pair.Key}");
                    var value = ApexBoxing.Unbox(pair.Value);
                    if (element == typeof(string) && value != null && value is not (string or ID))
                        return Fail("INVALID_INPUT", $"Unable to convert value '{value}' to Apex type String for Apex action {name} Parameter {parameter.Name}");
                    if (Numeric(value, element, "Parameter " + parameter.Name) is { } bad) return bad;
                }
                return null;
            }
            var members = element.GetMembers(FlowValues.Members).Where(m => m is FieldInfo or PropertyInfo).ToArray();
            var annotated = members.Any(Declared);
            foreach (var pair in input)
            {
                var member = members.FirstOrDefault(m => string.Equals(m.Name, pair.Key, StringComparison.OrdinalIgnoreCase));
                if (member == null || annotated && !Declared(member)) return Fail("INVALID_INPUT", $"An invocable variable wasn't found for Apex action {name}: {pair.Key}");
                if (Numeric(ApexBoxing.Unbox(pair.Value), FlowValues.MemberType(element, member.Name), "Variable " + member.Name) is { } bad) return bad;
            }
            foreach (var m in members)
                if (Wide18CFlow.IsRequired(element, m.Name) && !input.Any(p => string.Equals(p.Key, m.Name, StringComparison.OrdinalIgnoreCase) && ApexBoxing.Unbox(p.Value) != null))
                    return Fail("REQUIRED_FIELD_MISSING", "Missing required input parameter: " + m.Name);
            return null;
        }

        private Result Numeric(object value, ClrType target, string what)
        {
            if (value is not string s || s.Length == 0) return null;
            var t = ApexBoxing.Underlying(target) ?? Nullable.GetUnderlyingType(target) ?? target;
            if (t != typeof(int) && t != typeof(long) && t != typeof(decimal) && t != typeof(double)) return null;
            return decimal.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? null
                : Fail("INVALID_INPUT", $"Unable to convert value '{s}' to Apex type {Wide18CFlow.TypeName(t)} for Apex action {name} {what}: For input string: \"{s}\"");
        }

        public partial class Result
        {
            public override string ToString() => $"Result:[action={N(action)}, errors={N(errors)}, invocationParameters=(already output), outputParameters={N(outputParameters)}, success={N(success)}]";
        }

        public partial class Error
        {
            public override string ToString() => $"Error:[code={N(code)}, message={N(message)}]";
        }
    }
}
