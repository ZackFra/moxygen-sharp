namespace Apex.System;

// Evaluates flow formulas through the shared sformula adapter. Each flow
// merge field is bound to a flat synthetic identifier.
public static partial class FormulaRuntime
{
    internal static bool IsFlowGlobal(string path) => path != null && path.Contains('.') && IsGlobalPath(path);

    internal static DescribeFieldResult FlowField(string objectName, string field) =>
        SchemaCatalog.Contains(objectName) ? Describe(objectName, field) : null;

    internal static bool FlowRelationship(string objectName, string name, out string relationship, out string target)
    {
        relationship = null;
        target = null;
        if (!SchemaCatalog.Contains(objectName) || !TryRelationship(objectName, name, out relationship, out var targets) || targets.Length == 0)
        {
            return false;
        }

        target = targets[0];
        return true;
    }

    internal static SObject FlowRelated(SObject record, string relationship) => LoadRelated(record, relationship);

    internal static object FlowGlobal(string path)
    {
        var normalized = NormalizeFormula(path, "Account");
        var parts = normalized.Split('.');
        if (parts[0] == "$User" && parts.Length == 2)
        {
            return CurrentUserValue(parts[1]);
        }

        if (parts[0] == "$Label")
        {
            return CurrentLabelValue(parts[^1]);
        }

        var context = new Dictionary<string, object>(StringComparer.Ordinal);
        AddGlobalContext(context, normalized);
        object value = context;
        foreach (var part in parts)
        {
            value = value is Dictionary<string, object> nested && nested.TryGetValue(part, out var next) ? next : null;
        }

        return value;
    }

    internal static string NormalizeFlowGlobal(string path) => NormalizeFormula(path, "Account");

    internal static object EvaluateFlowFormula(
        string formula,
        DisplayType resultType,
        int? scale,
        IReadOnlyList<(string Name, DisplayType Type, object Value, object Prior, bool Changed)> inputs,
        IEnumerable<string> globals,
        bool isNew)
    {
        var types = new Dictionary<string, object>(StringComparer.Ordinal);
        var context = new Dictionary<string, object>(StringComparer.Ordinal);
        var prior = new Dictionary<string, object>(StringComparer.Ordinal);
        var changed = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var input in inputs)
        {
            types[input.Name] = FlowInputType(input.Type);
            context[input.Name] = ContextValue(input.Value, input.Type);
            prior[input.Name] = ContextValue(input.Prior, input.Type);
            changed[input.Name] = input.Changed;
        }

        foreach (var global in globals)
        {
            AddGlobalPathTypes(types, global);
            AddGlobalContext(context, global);
        }

        context[IsNewKey] = isNew;
        context[PriorKey] = prior;
        context[ChangedKey] = changed;
        var request = new Dictionary<string, object>
        {
            ["formula"] = ApplyRuntimeClock(NormalizeFlowFormula(formula)),
            ["blankAsZero"] = true,
            ["returnType"] = ReturnType(resultType),
            ["scale"] = scale,
            ["validation"] = true,
            ["inputTypes"] = types,
            ["context"] = context
        };
        if (!SformulaHost.TryEvaluate(request, out var raw))
        {
            throw new FlowException("The formula expression is invalid: " + formula);
        }

        var result = CoerceResult(raw, new FormulaDefinition { ResultType = resultType, Scale = scale ?? 0 });
        return result is decimal number && scale == 0
            ? global::System.Math.Round(number, 0, MidpointRounding.AwayFromZero)
            : result;
    }

    private static Dictionary<string, object> FlowInputType(DisplayType type) => type switch
    {
        DisplayType.BOOLEAN => new() { ["type"] = "boolean" },
        DisplayType.DOUBLE or DisplayType.INTEGER or DisplayType.LONG => new() { ["type"] = "number", ["precision"] = 18, ["scale"] = 6 },
        DisplayType.CURRENCY => new() { ["type"] = "currency", ["precision"] = 18, ["scale"] = 6 },
        DisplayType.PERCENT => new() { ["type"] = "percent", ["precision"] = 18, ["scale"] = 6 },
        DisplayType.DATE => new() { ["type"] = "date" },
        DisplayType.DATETIME => new() { ["type"] = "datetime" },
        DisplayType.TIME => new() { ["type"] = "time" },
        DisplayType.ID or DisplayType.REFERENCE => new() { ["type"] = "id" },
        DisplayType.PICKLIST => new() { ["type"] = "picklist" },
        DisplayType.MULTIPICKLIST => new() { ["type"] = "multipicklist" },
        _ => new() { ["type"] = "string" }
    };
}
