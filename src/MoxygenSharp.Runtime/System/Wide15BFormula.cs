using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

public static partial class FormulaRuntime
{
    private static readonly Regex Wide15BSyntax = new(
        @"""(?:\\.|[^""\\])*""|'(?:\\.|[^'\\])*'|/\*.*?\*/|(?<![\w.$])(?<rt>\$RecordType)(?=\s*\.)|(?<![\w$])(?<rel>[A-Za-z]\w*)\s*:\s*(?<type>[A-Za-z]\w*)(?=\s*\.)",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

    // $RecordType reads the record's own record type, and Owner:User names a polymorphic target.
    private static string Wide15BRewrite(string formula, string objectName)
    {
        if (string.IsNullOrEmpty(formula) || objectName == null) return formula;
        if (formula.IndexOf(':') < 0 && formula.IndexOf("$RecordType", StringComparison.OrdinalIgnoreCase) < 0) return formula;
        return Wide15BSyntax.Replace(formula, m =>
        {
            if (m.Groups["rt"].Success)
                return TryRelationship(objectName, "RecordType", out var name, out _) ? name : m.Value;
            if (!m.Groups["rel"].Success) return m.Value;
            var rel = m.Groups["rel"].Value;
            var type = m.Groups["type"].Value;
            var prefix = Regex.Match(formula.Substring(0, m.Index), @"(?:[A-Za-z]\w*\s*\.\s*)*$").Value;
            var targets = new[] { objectName };
            foreach (var step in prefix.Split('.', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (!TryRelationshipOnAny(targets, step, out _, out targets)) return m.Value;
            if (!TryRelationshipOnAny(targets, rel, out var relationship, out targets)) return m.Value;
            var target = targets.FirstOrDefault(t => string.Equals(t, type, StringComparison.OrdinalIgnoreCase));
            return target == null ? m.Value : relationship + "." + target;
        });
    }

    // Formula fields that treat blanks as zero do so inside ISBLANK and ISNULL too.
    private static Dictionary<string, object> FieldInputTypes(string objectName, string formula, bool blankAsZero)
    {
        var types = BuildInputTypes(objectName, formula);
        if (blankAsZero && formula != null && (formula.Contains("ISBLANK") || formula.Contains("ISNULL")))
            types["$moxygenZeroBlanks"] = new Dictionary<string, object> { ["type"] = "boolean" };
        return types;
    }

    // Validation rules keep blank $Setup numbers blank.
    private static Dictionary<string, object> ValidationInputTypes(string objectName, string formula)
    {
        var types = BuildInputTypes(objectName, formula);
        if (types.TryGetValue("$Setup", out var setup) && setup is Dictionary<string, object> root && root["properties"] is Dictionary<string, object> settings)
            foreach (var setting in settings.Values.OfType<Dictionary<string, object>>())
                if (setting["properties"] is Dictionary<string, object> members)
                    foreach (var member in members.Values.OfType<Dictionary<string, object>>())
                        if (member["type"] is "number" or "currency" or "percent") member["moxygenKeepBlank"] = true;
        return types;
    }

    // A formula field on a missing parent is still evaluated, with blank inputs.
    private static bool AddMissingParentFormula(Dictionary<string, object> context, SObject record, string relationship, string[] parts, int index)
    {
        if (record == null || index != parts.Length - 2 || !TryRelationship(record.ApiName, relationship, out var name, out var targets) || targets.Length != 1) return false;
        var describe = FieldDescribe(targets[0], parts[^1]);
        if (describe?.isCalculated() != true || describe.IsRollup() || describe.getType() == DisplayType.BOOLEAN) return false;
        var definition = Definition(targets[0], describe.getName());
        if (definition is not { Supported: true }) return false;
        var evaluation = Evaluate(SchemaCatalog.NewSObject(targets[0]), definition);
        if (!evaluation.Supported || evaluation.Value == null) return false;
        if (!context.TryGetValue(name, out var existing) || existing is not Dictionary<string, object> nested)
            context[name] = nested = new Dictionary<string, object>(StringComparer.Ordinal);
        nested[describe.getName()] = ContextValue(evaluation.Value, describe.getType());
        return true;
    }

    // Number formula fields declared with scale 0 round to whole numbers.
    private static decimal WholeNumber(decimal number, FormulaDefinition definition) =>
        definition.IsField && definition.Scale == 0 && number != decimal.Truncate(number)
        && definition.ResultType is DisplayType.DOUBLE or DisplayType.CURRENCY
        && Describe(definition.ObjectName, definition.FieldName)?.Metadata?.Precision != null
            ? global::System.Math.Round(number, 0, MidpointRounding.AwayFromZero) : number;

    // Values recalculated in memory stay on the record until the next recalculation.
    private static readonly global::System.Runtime.CompilerServices.ConditionalWeakTable<SObject, object> RecalculatedRecords = new();

    private static bool anyRecalculated;

    private static void MarkRecalculated(SObject record) { anyRecalculated = true; RecalculatedRecords.AddOrUpdate(record, record); }

    internal static void ForgetRecalculated(List<SObject> records)
    {
        if (anyRecalculated && records != null) foreach (var r in records) if (r != null) RecalculatedRecords.Remove(r);
    }

    private static bool KeepsRecalculated(SObject record, string field) =>
        anyRecalculated && RecalculatedRecords.TryGetValue(record, out _) && record.isSet(field);

    private static FormulaEvaluation EvaluateForRecalc(SObject source, FormulaDefinition definition, string field, List<FormulaRecalcFieldError> errors)
    {
        if (!definition.Supported || !(definition.Formula.Contains('/') || definition.Formula.Contains("MOD"))) return Evaluate(source, definition);
        SformulaHost.Strict = SformulaHost.Recalculating = true;
        SformulaHost.DividedByZero = false;
        try
        {
            var result = Evaluate(source, definition);
            if (!SformulaHost.DividedByZero) return result;
            errors.add(new FormulaRecalcFieldError(field, "Division by zero"));
            return FormulaEvaluation.Result(null);
        }
        finally { SformulaHost.Strict = SformulaHost.Recalculating = SformulaHost.DividedByZero = false; }
    }

    // recalculateFormulas returns numbers without trailing zeros.
    private static object Recalculated(object value) =>
        value is decimal number && number.Scale > 0
            ? decimal.Parse(number.ToString("0.############################", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) : value;
}

internal static partial class SformulaHost
{
    [ThreadStatic] internal static bool Recalculating;

    private static string WithZone(object request, string payload, ref string resultKey)
    {
        if (UserClock.Zone == null || resultKey == null || request is not Dictionary<string, object> fields
            || !fields.TryGetValue("formula", out var text) || text is not string formula
            || formula.IndexOf("DATEVALUE", StringComparison.OrdinalIgnoreCase) < 0) return payload;
        resultKey = UserClock.Zone.getID() + "|" + resultKey;
        return payload;
    }

    // DATEVALUE of a datetime is the date in the running user's time zone.
    private static string LocalDate(double milliseconds) =>
        UserClock.ToLocal(DateTime.UnixEpoch.AddMilliseconds(milliseconds)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static void RegisterWide15B(Jint.Engine created)
    {
        created.SetValue("moxygenLocalDate", new Func<double, string>(LocalDate));
        created.Execute(Wide15BAdapter);
    }

    private static string PatchWide15B(string bundle) => bundle
        .Replace("callee.name === 'ISBLANK' || callee.name === 'ISNULL' ? false : blankAsZero",
            "(callee.name === 'ISBLANK' || callee.name === 'ISNULL') && !typeDict['$moxygenZeroBlanks'] ? false : blankAsZero")
        .Replace("}, rexpression), returnType, blankAsZero);", "}, rexpression), returnType, returnType.moxygenKeepBlank ? false : blankAsZero);")
        .Replace("      case \"TEXT\":\n      case \"HYPERLINK\":",
            "      case \"CASE\":\n        if (argumentTypes[0] && argumentTypes[0].type === 'picklist') { return createCallExpression('$$MOXYGEN_PICKLIST_CASE$$', args); }\n        return expression;\n      case \"TEXT\":\n      case \"HYPERLINK\":");

    private const string Wide15BAdapter = @"
if (moxygenSformulaInternals) {
  var w15Types = moxygenSformulaInternals.types;
  var w15Context = moxygenSformulaInternals.context;
  var w15Day = 86400000;
  function w15Date(s) {
    if (s == null || s === '') { return null; }
    var m = /^(\d{4})-(\d{2})-(\d{2})$/.exec(String(s));
    return m ? Date.UTC(+m[1], +m[2] - 1, +m[3]) : null;
  }
  function w15Thursday(t) { return t + (3 - (new Date(t).getUTCDay() + 6) % 7) * w15Day; }
  function w15Add(name, impl) {
    w15Types[name] = w15Types.WEEKDAY;
    w15Context[name] = function (s) { var t = w15Date(s); return t == null ? null : impl(t); };
  }
  w15Add('DAYOFYEAR', function (t) { return Math.round((t - Date.UTC(new Date(t).getUTCFullYear(), 0, 1)) / w15Day) + 1; });
  w15Add('ISOYEAR', function (t) { return new Date(w15Thursday(t)).getUTCFullYear(); });
  w15Add('ISOWEEK', function (t) {
    var th = w15Thursday(t);
    return Math.floor((th - Date.UTC(new Date(th).getUTCFullYear(), 0, 1)) / w15Day / 7) + 1;
  });
  var w15IsPickval = w15Context.ISPICKVAL;
  w15Context.ISPICKVAL = function (v, s) {
    if (typeof v === 'string' && typeof s === 'string' && v !== '' && s !== '') { return v.toLowerCase() === s.toLowerCase(); }
    return w15IsPickval(v, s);
  };
  var w15Includes = w15Context.INCLUDES;
  w15Context.INCLUDES = function (v, s) {
    if (typeof v === 'string' && typeof s === 'string') { return w15Includes(v.toLowerCase(), s.toLowerCase()); }
    return w15Includes(v, s);
  };
  var w15Case = w15Context.CASE;
  w15Context['$$MOXYGEN_PICKLIST_CASE$$'] = function () {
    var a = Array.prototype.slice.call(arguments);
    for (var i = 0; i < a.length - 1; i += i === 0 ? 1 : 2) { if (typeof a[i] === 'string') { a[i] = a[i].toLowerCase(); } }
    return w15Case.apply(null, a);
  };
  var w15DateValue = w15Context.DATEVALUE;
  w15Context.DATEVALUE = function (s) {
    var m = typeof s === 'string' ? /^(\d{4})-(\d{2})-(\d{2})T(\d{2}):(\d{2}):(\d{2})(?:\.\d+)?(?:Z|[+-]00:?00)$/.exec(s) : null;
    if (!m) { return w15DateValue(s); }
    var t = Date.UTC(+m[1], +m[2] - 1, +m[3], +m[4], +m[5], +m[6]);
    return +m[1] < 100 ? w15DateValue(s) : moxygenLocalDate(t);
  };
}
";
}
