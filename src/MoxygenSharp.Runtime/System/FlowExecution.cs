using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Apex.ApexSharp.ApexAttributes;
using static Apex.System.FlowValues;
using ClrType = System.Type;

namespace Apex.System;

// One running flow interview.
internal sealed partial class FlowExecution
{
    private const int MaxElements = 2000;
    private static readonly Regex MergeField = new(@"\{!([^}]+)\}");
    private static readonly Regex FormulaToken = new(@"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|/\*.*?\*/|\{!([^}]+)\}", RegexOptions.Singleline);
    private static readonly Dictionary<string, MethodInfo> Invocables = new(StringComparer.OrdinalIgnoreCase);

    private readonly FlowDefinition flow;
    private readonly int nesting;
    private readonly Dictionary<string, object> values = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (object[] Items, int Index)> loops = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> evaluating = new(StringComparer.OrdinalIgnoreCase);
    private readonly string guid = Guid.NewGuid().ToString();
    private string faultMessage;
    private bool triggered;
    private bool isNew;
    private bool beforeSave;
    private Savepoint savepoint;

    public FlowExecution(FlowDefinition flow, int nesting)
    {
        if (nesting > 25)
        {
            throw new FlowException("Maximum subflow depth exceeded.");
        }

        this.flow = flow;
        this.nesting = nesting;
        foreach (var variable in flow.Variables.Values)
        {
            values[variable.Name] = variable.IsCollection ? new List<object>() : null;
        }

        foreach (var variable in flow.Variables.Values.Where(v => v.Default != null))
        {
            values[variable.Name] = ForVariable(variable, Value(variable.Default));
        }
    }

    private static object ForVariable(FlowVariable variable, object value)
    {
        if (variable.IsCollection)
        {
            return value switch
            {
                null => new List<object>(),
                IList list => new List<object>(list.Cast<object>().Select(item => Scalar(variable, item))),
                _ => new List<object> { Scalar(variable, value) }
            };
        }

        return Scalar(variable, value);
    }

    private static object Scalar(FlowVariable variable, object value) => variable.DataType switch
    {
        "SObject" => value is SObject record ? Clone(record) : value == null ? null : throw new FlowException("Variable " + variable.Name + " expects an sObject."),
        "Apex" => ApexBoxing.Unbox(value),
        _ => Coerce(value, Display(variable.DataType))
    };

    public void SetInput(string name, object value)
    {
        if (!flow.Variables.TryGetValue(name ?? "", out var variable) || !variable.IsInput)
        {
            throw new FlowException("The input variable " + name + " doesn't exist or isn't available for input in flow " + flow.Name + ".");
        }

        values[variable.Name] = ForVariable(variable, value);
    }

    public object GetOutput(string name)
    {
        if (!flow.Variables.TryGetValue(name ?? "", out var variable) || !variable.IsOutput)
        {
            throw new FlowException("The output variable " + name + " doesn't exist or isn't available for output in flow " + flow.Name + ".");
        }

        var value = values[variable.Name];
        if (!variable.IsCollection || value is not IList list)
        {
            return Copy(value);
        }

        ClrType element = variable.DataType switch
        {
            "SObject" => SchemaCatalog.NewSObject(variable.ObjectType).GetType(),
            "Apex" => FindType(variable.ApexClass) ?? typeof(object),
            _ => Display(variable.DataType) switch
            {
                DisplayType.DOUBLE or DisplayType.CURRENCY => typeof(decimal),
                DisplayType.BOOLEAN => typeof(bool),
                DisplayType.DATE => typeof(Date),
                DisplayType.DATETIME => typeof(Datetime),
                DisplayType.TIME => typeof(Time),
                _ => typeof(string)
            }
        };
        return ToClr(Copy(list), typeof(List<>).MakeGenericType(element));
    }

    // ---- Record triggers ----

    public void SetTrigger(SObject current, SObject prior, bool created, bool fast)
    {
        triggered = true;
        isNew = created;
        beforeSave = fast;
        values["$Record"] = current;
        values["$Record__Prior"] = prior;
    }

    public bool MeetsEntryCriteria()
    {
        var start = flow.Start;
        var current = (SObject)values["$Record"];
        var prior = (SObject)values["$Record__Prior"];
        var formula = start.Child("filterFormula")?.Value;
        if (!string.IsNullOrWhiteSpace(formula))
        {
            var met = Bool(Formula(formula, DisplayType.BOOLEAN, null));
            if (!met || prior == null || !start.Flag("doesRequireRecordChangedToMeetCriteria"))
            {
                return met;
            }

            values["$Record"] = prior;
            try
            {
                return !Bool(Formula(formula, DisplayType.BOOLEAN, null));
            }
            finally
            {
                values["$Record"] = current;
            }
        }

        if (!Filters(start, current, prior))
        {
            return false;
        }

        return prior == null || !start.Flag("doesRequireRecordChangedToMeetCriteria") || !Filters(start, prior, prior);
    }

    private bool Filters(XElement element, SObject record, SObject prior = null)
    {
        var filters = element.All("filters").ToArray();
        return Logic(element.Str("filterLogic"), filters.Length, i =>
        {
            var field = filters[i].Str("field");
            var op = filters[i].Str("operator");
            var right = Value(filters[i].Child("value"));
            var left = ReadField(record, field);
            if (op == "IsChanged")
            {
                return (prior != null && !Same(left, ReadField(prior, field), false)) == (right == null || Bool(right));
            }

            return Test(op, left, right, true);
        });
    }

    // ---- Execution ----

    public void Run() => Advance(flow.StartElement, false);

    // Returns the bulk element the interview stopped before, or null when it finished.
    private XElement Advance(string next, bool bulk)
    {
        while (!string.IsNullOrEmpty(next))
        {
            if (++executed > MaxElements)
            {
                throw new LimitException("Number of iterations exceeded.");
            }

            if (!flow.Nodes.TryGetValue(next, out var node))
            {
                throw new FlowException("The flow element " + next + " doesn't exist.");
            }

            var kind = node.Name.LocalName;
            if (bulk && Bulkable(kind, node))
            {
                executed--;
                return node;
            }

            switch (kind)
            {
                case "waits":
                    next = Wait(node);
                    break;
                case "collectionProcessors":
                    ProcessCollection(node);
                    next = node.Next();
                    break;
                case "orchestratedStages":
                    next = RunStage(node);
                    break;
                case "assignments":
                    foreach (var item in node.All("assignmentItems")) Assign(item);
                    next = node.Next();
                    break;
                case "decisions":
                    next = Decide(node);
                    break;
                case "transforms":
                    Transform(node);
                    next = node.Next();
                    break;
                case "loops":
                    next = Loop(node);
                    break;
                case "customErrors":
                    var message = node.Child("customErrorMessages");
                    throw new FlowCustomError(Interpolate(message.Child("errorMessage")?.Value ?? ""), message.Str("fieldSelection"));
                case "recordLookups" or "recordCreates" or "recordUpdates" or "recordDeletes" or "subflows" or "actionCalls" or "recordRollbacks":
                    try
                    {
                        Execute(kind, node);
                        next = node.Next();
                    }
                    catch (global::System.Exception error) when (error is not (LimitException or AssertException))
                    {
                        faultMessage = error.Message;
                        next = node.Next("faultConnector");
                        if (string.IsNullOrEmpty(next))
                        {
                            if (error is FlowException) throw;
                            throw new FlowException("An unhandled fault has occurred in this flow. " + error.Message, error);
                        }
                    }

                    break;
                default:
                    throw new FlowException("The flow element type " + kind + " isn't supported (" + node.Str("name") + ").");
            }
        }

        return null;
    }

    private void Execute(string kind, XElement node)
    {
        switch (kind)
        {
            case "recordLookups": Lookup(node); break;
            case "recordCreates": Create(node); break;
            case "recordUpdates": Update(node); break;
            case "recordDeletes": Delete(node); break;
            case "subflows": Subflow(node); break;
            case "actionCalls": Action(node); break;
            case "recordRollbacks":
                if (savepoint != null) LocalDatabase.RollbackHandler?.Invoke(savepoint);
                break;
        }
    }

    private string Decide(XElement node)
    {
        string chosen = null;
        var next = node.Next("defaultConnector");
        foreach (var rule in node.All("rules"))
        {
            values[rule.Str("name")] = false;
        }

        foreach (var rule in node.All("rules"))
        {
            var conditions = rule.All("conditions").ToArray();
            if (Logic(rule.Str("conditionLogic"), conditions.Length, i => Condition(conditions[i])))
            {
                chosen = rule.Str("name");
                next = rule.Next();
                break;
            }
        }

        if (chosen != null) values[chosen] = true;
        return next;
    }

    private bool Condition(XElement condition)
    {
        var reference = condition.Str("leftValueReference");
        var op = condition.Str("operator");
        var left = Resolve(reference);
        var right = Value(condition.Child("rightValue"));
        if (op == "IsChanged")
        {
            var dot = reference.IndexOf('.');
            var changed = dot > 0 && values.GetValueOrDefault("$Record__Prior") != null &&
                !Same(left, Resolve("$Record__Prior" + reference.Substring(dot)), false);
            return changed == (right == null || Bool(right));
        }

        if (op == "WasSet")
        {
            return (left != null) == (right == null || Bool(right));
        }

        return Test(op, left, right, false);
    }

    private string Loop(XElement node)
    {
        var name = node.Str("name");
        if (!loops.TryGetValue(name, out var state))
        {
            var items = (Resolve(node.Str("collectionReference")) as IList)?.Cast<object>().ToArray() ?? Array.Empty<object>();
            if (node.Str("iterationOrder") == "Desc") Array.Reverse(items);
            state = (items, -1);
        }

        var index = state.Index + 1;
        if (index >= state.Items.Length)
        {
            loops.Remove(name);
            return node.Next("noMoreValuesConnector");
        }

        loops[name] = (state.Items, index);
        Store(node.Str("assignNextValueToReference") ?? name, Copy(state.Items[index]));
        return node.Next("nextValueConnector");
    }

    // ---- Assignments ----

    private void Assign(XElement item)
    {
        var target = item.Str("assignToReference");
        var op = item.Str("operator");
        var value = Value(item.Child("value"));
        if (op == "Assign")
        {
            Store(target, value);
            return;
        }

        var current = Resolve(target);
        if (op == "AssignCount")
        {
            Store(target, (decimal)((value as IList)?.Count ?? 0));
            return;
        }

        if (current is IList list)
        {
            var items = new List<object>(list.Cast<object>());
            var incoming = value is IList many ? many.Cast<object>().Select(Copy).ToArray() : new[] { Copy(value) };
            switch (op)
            {
                case "Add": items.AddRange(incoming); break;
                case "AddAtStart": items.InsertRange(0, incoming); break;
                case "RemoveFirst":
                    var at = items.FindIndex(x => Same(x, value, false));
                    if (at >= 0) items.RemoveAt(at);
                    break;
                case "RemoveAll": items.RemoveAll(x => incoming.Any(y => Same(x, y, false))); break;
                case "RemoveUncommon": items.RemoveAll(x => !incoming.Any(y => Same(x, y, false))); break;
                case "RemoveBeforeFirst":
                    var before = items.FindIndex(x => Same(x, value, false));
                    if (before > 0) items.RemoveRange(0, before);
                    break;
                case "RemoveAfterFirst":
                    var after = items.FindIndex(x => Same(x, value, false));
                    if (after >= 0) items.RemoveRange(after + 1, items.Count - after - 1);
                    break;
                case "RemovePosition":
                    var position = (int)Number(value);
                    if (position >= 0 && position < items.Count) items.RemoveAt(position);
                    break;
                default: throw new FlowException("The assignment operator " + op + " isn't supported for collections.");
            }

            Store(target, items);
            return;
        }

        var type = TypeOf(target);
        if (op is "AddItem" or "RemoveFirst" or "RemoveAll")
        {
            var parts = (Text(current) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
            var added = (Text(value) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries);
            if (op == "AddItem") parts.AddRange(added.Where(a => !parts.Contains(a)));
            else parts.RemoveAll(p => added.Contains(p));
            Store(target, string.Join(";", parts));
            return;
        }

        if (op is not ("Add" or "Subtract"))
        {
            throw new FlowException("The assignment operator " + op + " isn't supported.");
        }

        var sign = op == "Add" ? 1 : -1;
        if (IsNumeric(type)) Store(target, Number(current) + sign * Number(value));
        else if (type == DisplayType.DATE) Store(target, current is Date date ? date.addDays(sign * (int)Number(value)) : null);
        else if (type == DisplayType.DATETIME) Store(target, current is Datetime time ? Datetime.newInstance(time.getTime() + (long)(sign * Number(value) * 86400000m)) : null);
        else if (op == "Add") Store(target, (Text(current) ?? "") + (Text(value) ?? ""));
        else throw new FlowException("The assignment operator Subtract isn't supported for " + target + ".");
    }

    private void Store(string target, object value)
    {
        var dot = target.IndexOf('.');
        if (dot < 0)
        {
            values[target] = flow.Variables.TryGetValue(target, out var variable) ? ForVariable(variable, value) : Copy(value);
            return;
        }

        var holder = Resolve(target.Substring(0, dot));
        var field = target.Substring(dot + 1);
        if (holder == null && flow.Variables.TryGetValue(target.Substring(0, dot), out var owner) && owner.DataType == "SObject")
        {
            values[owner.Name] = holder = SchemaCatalog.NewSObject(owner.ObjectType);
        }

        if (holder is SObject record) WriteField(record, field, value);
        else if (holder is Dictionary<string, object> outputs) outputs[field] = value;
        else if (holder != null) SetMember(holder, field, value);
        else throw new FlowException("The flow failed to access the value for " + target + " because it hasn't been set or assigned.");
    }

    // ---- Values ----

    private object Value(XElement element)
    {
        var child = element?.Elements().FirstOrDefault();
        if (child == null)
        {
            return null;
        }

        var text = child.Value;
        return child.Name.LocalName switch
        {
            "stringValue" => Interpolate(text),
            "numberValue" => decimal.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture),
            "booleanValue" => Bool(text),
            "dateValue" => Date.valueOf(text.Trim()),
            "dateTimeValue" => ParseDatetime(text.Trim()),
            "timeValue" => Coerce(text.Trim(), DisplayType.TIME),
            "elementReference" => Resolve(text.Trim()),
            "formulaExpression" => Formula(text, Display(child.Parent.Str("formulaDataType")), null),
            "collectionElements" => new List<object>(element.All("collectionElements").Select(Value)),
            "sobjectValue" => throw new FlowException("Literal sObject values aren't supported."),
            _ => null
        };
    }

    private string Interpolate(string text) =>
        text.Contains("{!") ? MergeField.Replace(text, m => Text(Resolve(m.Groups[1].Value.Trim())) ?? "") : text;

    private object Resolve(string reference)
    {
        var parts = reference.Split('.');
        var root = parts[0];
        object value;
        if (root.StartsWith("$") && !values.ContainsKey(root))
        {
            var member = parts.Length > 1 ? parts[1] : "";
            if (root.Equals("$GlobalConstant", StringComparison.OrdinalIgnoreCase))
            {
                return member.ToLowerInvariant() switch { "true" => true, "false" => false, _ => "" };
            }

            if (root.Equals("$Flow", StringComparison.OrdinalIgnoreCase))
            {
                return member.ToLowerInvariant() switch
                {
                    "currentdate" => Date.today(),
                    "currentdatetime" => Datetime.now(),
                    "faultmessage" => faultMessage,
                    "interviewguid" => guid,
                    "interviewstarttime" => Datetime.now(),
                    _ => null
                };
            }

            if (FormulaRuntime.IsFlowGlobal(reference))
            {
                return FormulaRuntime.FlowGlobal(reference);
            }

            return null;
        }

        if (flow.Constants.TryGetValue(root, out var constant)) value = Coerce(Value(constant.Child("value")), Display(constant.Str("dataType")));
        else if (flow.Formulas.TryGetValue(root, out var formula)) value = EvaluateFormula(root, formula);
        else if (flow.Templates.TryGetValue(root, out var template)) value = Interpolate(template.Child("text")?.Value ?? "");
        else if (flow.Outcomes.Contains(root)) value = values.GetValueOrDefault(root) ?? false;
        else if (!values.TryGetValue(root, out value) && !flow.Nodes.ContainsKey(root))
        {
            throw new FlowException("The flow resource " + root + " doesn't exist.");
        }

        for (var i = 1; i < parts.Length && value != null; i++)
        {
            var part = parts[i];
            if (value is SObject record)
            {
                if (i < parts.Length - 1)
                {
                    var (name, qualifier) = SplitQualifier(part);
                    value = FormulaRuntime.FlowRelationship(record.ApiName, name, out var relationship, out _)
                        ? FormulaRuntime.FlowRelated(record, relationship)
                        : record.getSObject(name);
                    if (qualifier != null && value is SObject related && !related.ApiName.Equals(qualifier, StringComparison.OrdinalIgnoreCase))
                    {
                        value = null;
                    }
                }
                else
                {
                    value = ReadField(record, part);
                }
            }
            else if (value is Dictionary<string, object> outputs)
            {
                value = outputs.GetValueOrDefault(part);
            }
            else
            {
                value = GetMember(value, part);
            }
        }

        return value;
    }

    private static (string, string) SplitQualifier(string part)
    {
        var colon = part.IndexOf(':');
        return colon < 0 ? (part, null) : (part.Substring(0, colon), part.Substring(colon + 1));
    }

    private string ObjectOf(string root, int hops = 0)
    {
        if (root.StartsWith("$Record", StringComparison.OrdinalIgnoreCase)) return flow.TriggerObject;
        if (flow.Variables.TryGetValue(root, out var variable)) return variable.ObjectType;
        if (hops > 10 || !flow.Nodes.TryGetValue(root, out var node)) return null;
        return node.Str("object") ?? (node.Str("collectionReference") is { } source ? ObjectOf(source.Split('.')[0], hops + 1) : null);
    }

    private DisplayType TypeOf(string reference)
    {
        var parts = reference.Split('.');
        var root = parts[0];
        if (parts.Length == 1)
        {
            if (flow.Variables.TryGetValue(root, out var variable)) return Display(variable.DataType);
            if (flow.Constants.TryGetValue(root, out var constant)) return Display(constant.Str("dataType"));
            if (flow.Formulas.TryGetValue(root, out var formula)) return Display(formula.Str("dataType"));
            if (flow.Outcomes.Contains(root)) return DisplayType.BOOLEAN;
            return Infer(Resolve(reference));
        }

        var owner = ObjectOf(root);
        if (owner != null)
        {
            for (var i = 1; i < parts.Length - 1 && owner != null; i++)
            {
                var (name, qualifier) = SplitQualifier(parts[i]);
                owner = qualifier ?? (FormulaRuntime.FlowRelationship(owner, name, out _, out var target) ? target : null);
            }

            var field = FormulaRuntime.FlowField(owner, parts[^1]);
            if (field != null) return field.getType();
        }

        return Infer(Resolve(reference));
    }

    // ---- Formulas ----

    private object EvaluateFormula(string name, XElement formula)
    {
        if (!evaluating.Add(name))
        {
            throw new FlowException("The formula " + name + " refers to itself.");
        }

        try
        {
            var type = Display(formula.Str("dataType"));
            return Formula(formula.Child("expression")?.Value ?? "", type, IsNumeric(type) ? formula.Int("scale") : null);
        }
        finally
        {
            evaluating.Remove(name);
        }
    }

    private object Formula(string expression, DisplayType type, int? scale)
    {
        var inputs = new List<(string, DisplayType, object, object, bool)>();
        var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var globals = new List<string>();
        var rewritten = FormulaToken.Replace(FormulaRuntime.BraceFlowReferences(expression), m =>
        {
            if (!m.Groups[1].Success) return m.Value;
            var reference = m.Groups[1].Value.Trim();
            if (FormulaRuntime.IsFlowGlobal(reference))
            {
                var global = FormulaRuntime.NormalizeFlowGlobal(reference);
                globals.Add(global);
                return global;
            }

            if (names.TryGetValue(reference, out var known)) return known;
            var name = "moxygenFlow" + names.Count;
            names[reference] = name;
            var value = Resolve(reference);
            var inputType = TypeOf(reference);
            if (value is IList or SObject) value = Text(value);
            var prior = value;
            var changed = false;
            var triggerRoot = flow.ProcessCurrent ?? "$Record";
            if (triggered && reference.StartsWith(triggerRoot + ".", StringComparison.OrdinalIgnoreCase) && values["$Record__Prior"] != null)
            {
                prior = Resolve("$Record__Prior" + reference.Substring(triggerRoot.Length));
                changed = !Same(value, prior, false);
            }

            if (inputType == DisplayType.BOOLEAN)
            {
                value = Bool(value);
                prior = Bool(prior);
            }

            inputs.Add((name, inputType, value, prior, changed));
            return name;
        });

        return FormulaRuntime.EvaluateFlowFormula(rewritten, type, scale, inputs, globals, isNew);
    }

    // ---- Records ----

    private static string RequireObject(string name)
    {
        if (!SchemaCatalog.Contains(name))
        {
            throw new FlowException("The object " + name + " doesn't exist.");
        }

        return SchemaCatalog.GetType(name).getDescribe().getName();
    }

    private SObject[] Query(XElement node)
    {
        var type = RequireObject(node.Str("object"));
        foreach (var filter in node.All("filters"))
        {
            var field = filter.Str("field");
            if (FormulaRuntime.FlowField(type, field) == null)
            {
                throw new FlowException("The field " + field + " doesn't exist on " + type + ".");
            }
        }

        Wide4ECompat.PrepareFlowLookup(type);
        var rows = (LocalDatabase.AllHandler?.Invoke(type) ?? Enumerable.Empty<SObject>())
            .Where(r => r != null && !r.IsDeleted && Filters(node, r))
            .ToArray();
        var sort = node.Str("sortField");
        if (sort != null)
        {
            var descending = string.Equals(node.Str("sortOrder"), "Desc", StringComparison.OrdinalIgnoreCase);
            var comparer = Comparer<object>.Create((a, b) => a == null || b == null ? (a == null ? (b == null ? 0 : -1) : 1) : Compare(a, b, true));
            rows = (descending ? rows.OrderByDescending(r => ReadField(r, sort), comparer) : rows.OrderBy(r => ReadField(r, sort), comparer)).ToArray();
        }

        return rows;
    }

    private void Lookup(XElement node)
    {
        var rows = Query(node);
        var output = node.Str("outputReference");
        var manual = node.All("outputAssignments").ToArray();
        var many = output != null
            ? flow.Variables.TryGetValue(output, out var target) && target.IsCollection
            : manual.Length == 0 && node.Str("getFirstRecordOnly") is "false";
        if (!many) rows = rows.Take(1).ToArray();
        else if (Value(node.Child("limit")) is { } limit) rows = rows.Take((int)Number(limit)).ToArray();
        Limits.recordQuery(rows.Length);

        if (manual.Length > 0)
        {
            foreach (var assignment in manual)
            {
                if (rows.Length > 0) Store(assignment.Str("assignToReference"), ReadField(rows[0], assignment.Str("field")));
                else if (node.Flag("assignNullValuesIfNoRecordsFound")) Store(assignment.Str("assignToReference"), null);
            }

            return;
        }

        var fields = node.All("queriedFields").Select(f => f.Value.Trim()).ToArray();
        object Project(SObject row)
        {
            if (fields.Length == 0)
            {
                var copy = Clone(row);
                FormulaRuntime.Apply(copy);
                return copy;
            }

            var projected = SchemaCatalog.NewSObject(row.ApiName);
            projected.Id = row.Id;
            foreach (var field in fields) projected.put(field, ReadField(row, field));
            return projected;
        }

        object result = many ? new List<object>(rows.Select(Project)) : rows.Length > 0 ? Project(rows[0]) : null;
        Store(output ?? node.Str("name"), result);
    }

    private SObject[] Records(string reference) => Resolve(reference) switch
    {
        SObject record => new[] { record },
        IList list => list.Cast<SObject>().Where(r => r != null).ToArray(),
        _ => Array.Empty<SObject>()
    };

    private void Dml(string operation, List<SObject> records, Action done = null)
    {
        if (beforeSave)
        {
            throw new FlowException("Before-save flows can't perform DML.");
        }

        var write = new FlowWrite(operation, records, done);
        if (deferred != null)
        {
            deferred.Add(write);
            return;
        }

        savepoint ??= LocalDatabase.SetSavepointHandler?.Invoke();
        FlowWrite.Perform(operation, records);
        done?.Invoke();
    }

    private static readonly HashSet<string> SystemFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "Id", "IsDeleted", "CreatedDate", "CreatedById", "LastModifiedDate", "LastModifiedById", "SystemModstamp", "LastViewedDate", "LastReferencedDate"
    };

    private static SObject Writable(SObject record, bool update)
    {
        var copy = SchemaCatalog.NewSObject(record.ApiName);
        if (update) copy.Id = record.Id;
        foreach (var pair in record.getPopulatedFieldsAsMap())
        {
            if (SystemFields.Contains(pair.Key)) continue;
            var field = FormulaRuntime.FlowField(record.ApiName, pair.Key);
            if (field != null && (update ? field.SchemaUpdateable : field.SchemaCreateable))
            {
                copy.put(field.getName(), pair.Value);
            }
        }

        return copy;
    }

    private void ApplyInputs(XElement node, SObject record)
    {
        foreach (var input in node.All("inputAssignments"))
        {
            WriteField(record, input.Str("field"), Value(input.Child("value")));
        }
    }

    private void Create(XElement node)
    {
        var reference = node.Str("inputReference");
        if (reference != null)
        {
            var records = Records(reference);
            if (records.Length == 0) return;
            var copies = new List<SObject>(records.Select(r => Writable(r, false)));
            if (EventBusRuntime.IsEvent(copies[0].ApiName))
            {
                EventBusRuntime.Publish(copies);
                return;
            }
            Dml("insert", copies, () => { for (var i = 0; i < records.Length; i++) records[i].Id = copies[i].Id; });
            return;
        }

        var created = SchemaCatalog.NewSObject(RequireObject(node.Str("object")));
        ApplyInputs(node, created);
        if (EventBusRuntime.IsEvent(created.ApiName))
        {
            EventBusRuntime.Publish(new List<SObject> { created });
            return;
        }
        Dml("insert", new List<SObject> { created }, () => Store(node.Str("assignRecordIdToReference") ?? node.Str("name"), created.Id?.ToString()));
    }

    private void Update(XElement node)
    {
        var reference = node.Str("inputReference");
        var hasInputs = node.All("inputAssignments").Any();
        if (reference != null)
        {
            var records = Records(reference);
            if (!hasInputs)
            {
                if (records.Length > 0) Dml("update", new List<SObject>(records.Select(r => Writable(r, true))));
                return;
            }

            var patches = new List<SObject>();
            foreach (var record in records.Where(r => Filters(node, r)))
            {
                ApplyInputs(node, record);
                if (beforeSave) continue;
                var patch = SchemaCatalog.NewSObject(record.ApiName);
                patch.Id = record.Id;
                foreach (var input in node.All("inputAssignments"))
                {
                    patch.put(input.Str("field"), record.get(input.Str("field")));
                }

                patches.Add(patch);
            }

            if (patches.Count > 0) Dml("update", patches);
            return;
        }

        var updates = new List<SObject>();
        foreach (var row in Query(node))
        {
            var patch = SchemaCatalog.NewSObject(row.ApiName);
            patch.Id = row.Id;
            ApplyInputs(node, patch);
            updates.Add(patch);
        }

        if (updates.Count > 0) Dml("update", updates);
        if (flow.IsProcess && updates.Count > 0) RefreshProcess();
    }

    private void Delete(XElement node)
    {
        var reference = node.Str("inputReference");
        var records = new List<SObject>((reference != null ? Records(reference) : Query(node)).Select(Clone));
        if (records.Count > 0) Dml("delete", records);
    }

    // ---- Subflows and actions ----

    private void Subflow(XElement node)
    {
        var name = node.Str("flowName");
        var definition = FlowRuntime.Find(name) ?? throw new FlowException("The subflow " + name + " doesn't exist.");
        var child = new FlowExecution(definition, nesting + 1);
        foreach (var input in node.All("inputAssignments"))
        {
            child.SetInput(input.Str("name"), Value(input.Child("value")));
        }

        child.Run();
        var outputs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        foreach (var variable in definition.Variables.Values.Where(v => v.IsOutput))
        {
            outputs[variable.Name] = child.values[variable.Name];
        }

        values[node.Str("name")] = outputs;
        foreach (var output in node.All("outputAssignments"))
        {
            Store(output.Str("assignToReference"), outputs.GetValueOrDefault(output.Str("name")));
        }
    }

    private static IEnumerable<ClrType> UserTypes()
    {
        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic || !assembly.GetReferencedAssemblies().Any(a => a.Name == "MoxygenSharp.Runtime")) continue;
            ClrType[] types;
            try { types = assembly.GetTypes(); }
            catch (ReflectionTypeLoadException error) { types = error.Types.Where(t => t != null).ToArray(); }
            foreach (var type in types) yield return type;
        }
    }

    private static ClrType FindType(string name) =>
        name == null ? null : UserTypes().FirstOrDefault(t => t.Name.Equals(name.Split('.', '$').Last(), StringComparison.OrdinalIgnoreCase));

    private void Action(XElement node)
    {
        var kind = node.Str("actionType");
        var name = node.Str("actionName");
        if (string.Equals(kind, "emailSimple", StringComparison.OrdinalIgnoreCase)) { EmailSimple(node); return; }
        if (flow.IsProcess && kind is "emailAlert" or "chatterPost") return;
        if (!string.Equals(kind, "apex", StringComparison.OrdinalIgnoreCase))
        {
            throw new FlowException("The action type " + kind + " isn't supported.");
        }

        var method = Invocable(name);
        var parameters = method.GetParameters();
        var arguments = new object[parameters.Length];
        if (parameters.Length > 0) arguments[0] = ToClr(new List<object> { ActionInput(method, node) }, parameters[0].ParameterType);
        var result = Invoke(method, arguments);
        ActionOutput(method, node, result is IList { Count: > 0 } results ? FromClr(results[0]) : null);
    }

    private static MethodInfo Invocable(string name)
    {
        if (!Invocables.TryGetValue(name, out var method))
        {
            var type = FindType(name) ?? throw new FlowException("The Apex class " + name + " doesn't exist.");
            method = type.GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static)
                .FirstOrDefault(m => m.IsDefined(typeof(InvocableMethodAttribute), false))
                ?? throw new FlowException("The Apex class " + name + " has no @InvocableMethod.");
            Invocables[name] = method;
        }

        return method;
    }

    private object ActionInput(MethodInfo method, XElement node)
    {
        var inputs = node.All("inputParameters").ToArray();
        var element = ElementType(method.GetParameters()[0].ParameterType) ?? throw new FlowException("@InvocableMethod requires a list parameter.");
        if (IsSimple(element) || typeof(SObject).IsAssignableFrom(element) || ElementType(element) != null)
        {
            return inputs.Length > 0 ? Value(inputs[0].Child("value")) : null;
        }

        var argument = Activator.CreateInstance(element, true);
        foreach (var input in inputs) SetMember(argument, input.Str("name"), Value(input.Child("value")));
        return argument;
    }

    private static object Invoke(MethodInfo method, object[] arguments)
    {
        try
        {
            return method.Invoke(null, arguments);
        }
        catch (TargetInvocationException error) when (error.InnerException != null)
        {
            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    private void ActionOutput(MethodInfo method, XElement node, object first)
    {
        var returned = ElementType(method.ReturnType);
        var complex = returned != null && !IsSimple(returned) && !typeof(SObject).IsAssignableFrom(returned) && ElementType(returned) == null;
        var outputs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        if (complex && first != null)
        {
            foreach (var field in returned.GetFields(FlowValues.Members)) outputs[field.Name] = FromClr(field.GetValue(first));
            foreach (var property in returned.GetProperties(FlowValues.Members)) outputs[property.Name] = FromClr(property.GetValue(first));
        }
        else
        {
            outputs["output"] = first;
        }

        values[node.Str("name")] = complex ? outputs : first;
        foreach (var output in node.All("outputParameters"))
        {
            Store(output.Str("assignToReference"), complex ? outputs.GetValueOrDefault(output.Str("name")) : first);
        }
    }

    private static bool IsSimple(ClrType type)
    {
        type = ApexBoxing.Underlying(type) ?? Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type == typeof(string) || type == typeof(decimal) || type == typeof(ID) ||
            type == typeof(Date) || type == typeof(Datetime) || type == typeof(Time) || type == typeof(object);
    }
}
