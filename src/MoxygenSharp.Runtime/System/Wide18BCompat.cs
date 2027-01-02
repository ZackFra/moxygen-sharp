using System.Globalization;
using System.Text.RegularExpressions;

namespace Apex.System;

public partial class SObject
{
    // Direct access to an unset checkbox reads false; get() still returns null.
    public bool? CheckboxField(string fieldName) => GeneratedFieldAccess.Flag(get(fieldName)) ?? false;

    // The text form of a record lists its own fields and leaves out related records.
    internal IEnumerable<KeyValuePair<string, object>> TextFields()
    {
        var map = UserPopulatedFields();
        foreach (var pair in map)
        {
            if (parents.Count > 0 && parents.ContainsKey(pair.Key) && !fields.ContainsKey(pair.Key)) continue;
            if (children.Count > 0 && children.ContainsKey(pair.Key) && !fields.ContainsKey(pair.Key)) continue;
            if (selected != null && !selected.Contains(pair.Key) && UnselectedDerived(pair.Key)) continue;
            var shown = JsonShown(pair.Key, pair.Value);
            yield return ReferenceEquals(shown, pair.Value) ? pair : new(pair.Key, shown);
        }
    }

    private bool UnselectedDerived(string field) =>
        field.EndsWith("__c", StringComparison.OrdinalIgnoreCase) ? FormulaRuntime.IsCalculated(ApiName, field)
        : IsActivityRow && SoqlCompat.Same(field, "AccountId");

    private bool IsActivityRow => ApiName is "Task" or "Event";

    // AccountId of an activity is derived in the database only.
    private CallerState HoldActivity(CallerState state)
    {
        if (!IsActivityRow) return state;
        state ??= new CallerState();
        state.Activity = true;
        state.HadAccount = fields.TryGetValue("AccountId", out state.HeldAccount);
        return state;
    }

    private void RestoreActivity(CallerState state)
    {
        if (!state.Activity) return;
        if (state.HadAccount) fields["AccountId"] = state.HeldAccount;
        else fields.Remove("AccountId");
    }

    // Recalculated formulas become readable even when the query left them out.
    internal void PutRecalculated(string field, object value)
    {
        if (selected != null && !selected.Contains(field))
        {
            selected = new HashSet<string>(selected, selected.Comparer) { field };
        }
        put(field, value);
        if (value == null && selected != null) fields.TryAdd(field, null);
    }

    private string[] queriedInputs;

    internal void NoteQueriedInputs(string[] names) => queriedInputs = names;

    internal void CopyQueriedInputs(SObject from) => queriedInputs = from.queriedInputs;

    // Scale of a number that recalculateFormulas reads from this record.
    internal int InputScale(string field, SObject stored)
    {
        if (!fields.TryGetValue(field, out var v) || v == null || !SoqlCompat.IsNumber(v)) return 0;
        var number = SoqlCompat.Number(v);
        int scale = number.Scale;
        if (queriedInputs != null && queriedInputs.Contains(field, StringComparer.OrdinalIgnoreCase))
        {
            var origin = stored ?? (Id == null ? null : SoqlCompat.Stored(Id));
            var untouched = origin == null ? Id == null : origin.GetStoredField(field) is { } o && SoqlCompat.IsNumber(o) && SoqlCompat.Number(o) == number;
            if (untouched && SoqlCompat.Field(ApiName, field) is { } f) scale = global::System.Math.Max(scale, f.getScale());
        }
        return scale;
    }
}

public static partial class FormulaRuntime
{
    private static readonly Regex Arithmetic = new(@"^[\s\w.+*()-]+$", RegexOptions.Compiled);
    private static readonly Regex Operand = new(@"\d+(?:\.\d+)?|[A-Za-z_]\w*", RegexOptions.Compiled);

    // Simple arithmetic keeps the scale of its operands, up to the scale of the formula field.
    private static object Recalculated(object value, FormulaDefinition definition, SObject record, SObject stored)
    {
        var trimmed = Recalculated(value);
        if (trimmed is not decimal number || definition.Scale <= 0 || definition.ResultType is not (DisplayType.DOUBLE or DisplayType.CURRENCY)) return trimmed;
        var text = Describe(definition.ObjectName, definition.FieldName)?.getCalculatedFormula();
        if (text == null || !Arithmetic.IsMatch(text) || Regex.IsMatch(text, @"\w\s*\(") || Regex.IsMatch(text, @"[A-Za-z_]\w*\s*\.")) return trimmed;
        var scale = 0;
        foreach (var term in text.Split('+', '-'))
        {
            var product = 0;
            foreach (Match m in Operand.Matches(term))
            {
                var t = m.Value;
                var dot = t.IndexOf('.');
                product += char.IsDigit(t[0]) ? (dot < 0 ? 0 : t.Length - dot - 1) : record.InputScale(t, stored);
            }
            scale = global::System.Math.Max(scale, product);
        }
        scale = global::System.Math.Min(scale, definition.Scale);
        return scale <= number.Scale ? trimmed : decimal.Parse(number.ToString("F" + scale, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
    }
}
