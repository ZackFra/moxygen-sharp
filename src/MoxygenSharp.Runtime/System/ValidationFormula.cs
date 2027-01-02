using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Apex.System;

// Evaluates validation rule conditions through the shared sformula adapter.
public static partial class FormulaRuntime
{
    private const string IsNewKey = "$moxygenIsNew";
    private const string PriorKey = "$moxygenPrior";
    private const string ChangedKey = "$moxygenChanged";

    private static readonly Dictionary<string, Regex> ValidationPatterns = new(StringComparer.Ordinal);

    internal static FormulaDefinition CompileValidation(string objectName, string ruleName, string condition)
    {
        var formula = NormalizeFormula(condition, objectName);
        var inputTypes = ValidationInputTypes(objectName, formula);
        var compiled = !string.IsNullOrWhiteSpace(formula) && SformulaHost.TryCompileValidation(formula, inputTypes, out var fields)
            ? fields
            : null;
        return new FormulaDefinition
        {
            ObjectName = objectName,
            FieldName = "validationRule:" + ruleName,
            Formula = formula,
            ResultType = DisplayType.BOOLEAN,
            // Salesforce validation rules treat blank number fields as zero.
            TreatBlanksAsZero = true,
            ReferencedFields = compiled ?? Array.Empty<string>(),
            InputTypes = inputTypes,
            Supported = compiled != null
        };
    }

    // prior is null when the record is being inserted.
    internal static bool ValidationFails(FormulaDefinition definition, SObject current, SObject prior)
    {
        if (definition == null || !definition.Supported)
        {
            return false;
        }

        try
        {
            var fields = definition.ReferencedFields;
            var context = BuildContext(current, WithFields(definition, fields.Where(f => !f.StartsWith("$moxygen", StringComparison.Ordinal))));

            // On insert, PRIORVALUE returns the value of the field being checked.
            var previous = prior ?? current;
            var priorPrefix = PriorKey + ".";
            var changedPrefix = ChangedKey + ".";
            context[IsNewKey] = prior == null;
            context[PriorKey] = BuildContext(previous, WithFields(definition, fields
                .Where(f => f.StartsWith(priorPrefix, StringComparison.Ordinal))
                .Select(f => f.Substring(priorPrefix.Length))));

            var changed = new Dictionary<string, object>(StringComparer.Ordinal);
            foreach (var key in fields.Where(f => f.StartsWith(changedPrefix, StringComparison.Ordinal)).Select(f => f.Substring(changedPrefix.Length)))
            {
                var path = WithFields(definition, new[] { key.Replace('$', '.') });
                // ISCHANGED is always false for newly created records.
                changed[key] = prior != null && !SameValue(LeafValue(BuildContext(current, path)), LeafValue(BuildContext(prior, path)));
            }

            context[ChangedKey] = changed;
            var request = new Dictionary<string, object>
            {
                ["formula"] = ApplyRuntimeClock(definition.Formula),
                ["blankAsZero"] = true,
                ["returnType"] = "boolean",
                ["validation"] = true,
                ["inputTypes"] = definition.InputTypes,
                ["context"] = context
            };
            return SformulaHost.TryEvaluate(request, out var raw) && raw != null && (bool)AsBool(raw);
        }
        catch (Exception)
        {
            return false;
        }
    }

    // REGEX matches the entire text, like Java's Pattern.matches.
    internal static bool MatchesValidationRegex(string text, string pattern)
    {
        if (!ValidationPatterns.TryGetValue(pattern, out var regex))
        {
            regex = new Regex(@"\A(?:" + pattern + @")\z", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(2));
            ValidationPatterns[pattern] = regex;
        }

        return regex.IsMatch(text ?? string.Empty);
    }

    private static FormulaDefinition WithFields(FormulaDefinition definition, IEnumerable<string> fields) => new()
    {
        ObjectName = definition.ObjectName,
        FieldName = definition.FieldName,
        Formula = definition.Formula,
        ReferencedFields = fields.ToArray(),
        InputTypes = definition.InputTypes,
        Supported = true
    };

    private static object LeafValue(Dictionary<string, object> context)
    {
        var value = context.Values.FirstOrDefault();
        return value is Dictionary<string, object> nested ? LeafValue(nested) : value;
    }

    private static bool SameValue(object left, object right)
    {
        if (left is bool || right is bool)
        {
            return (left is true) == (right is true);
        }

        if (left is string { Length: 0 }) left = null;
        if (right is string { Length: 0 }) right = null;
        if (left == null || right == null)
        {
            return left == null && right == null;
        }

        if (left is decimal a && right is decimal b)
        {
            return a == b;
        }

        return string.Equals(Convert.ToString(left, CultureInfo.InvariantCulture), Convert.ToString(right, CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }
}
