using System;
using System.Collections.Generic;
using System.Globalization;

namespace Apex.System;

internal static partial class RollupRuntime
{
    [ThreadStatic]
    private static HashSet<string> evaluating;

    public static bool IsRollup(string objectName, string fieldName) =>
        Describe(objectName, fieldName)?.IsRollup() == true;

    public static object Read(SObject record, string fieldName)
    {
        var describe = Describe(record?.ApiName, fieldName);
        if (record == null || describe?.IsRollup() != true)
        {
            return record?.GetStoredField(fieldName);
        }

        if (Pinned.TryGetValue(record, out var pinned) && pinned.TryGetValue(describe.getName(), out var prior)) return prior;

        evaluating ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var key = (record.Id?.ToString() ?? record.GetHashCode().ToString(CultureInfo.InvariantCulture)) + ":" + record.ApiName + "." + describe.getName();
        if (!evaluating.Add(key))
        {
            return EmptyValue(describe);
        }

        try
        {
            return Aggregate(record, describe);
        }
        catch (Exception)
        {
            return record.isSet(fieldName) ? record.GetStoredField(fieldName) : EmptyValue(describe);
        }
        finally
        {
            evaluating.Remove(key);
        }
    }

    private static object Aggregate(SObject record, DescribeFieldResult describe)
    {
        var operation = (describe.getSummaryOperation() ?? string.Empty).Trim().ToLowerInvariant();
        if (operation is not ("count" or "sum" or "min" or "max"))
        {
            return EmptyValue(describe);
        }

        if (!TrySplit(describe.getSummaryForeignKey(), out var childObject, out var foreignKey))
        {
            return EmptyValue(describe);
        }

        var parentId = record.Id;
        if (parentId == null)
        {
            return EmptyValue(describe);
        }

        TrySplit(describe.getSummarizedField(), out _, out var summarizedField);
        var filters = ReadFilters(describe);
        var children = LoadChildren(childObject, foreignKey, parentId, summarizedField, filters);
        var matching = new List<SObject>();
        foreach (var child in children)
        {
            if (MatchesFilters(child, filters))
            {
                matching.Add(child);
            }
        }

        if (operation == "count")
        {
            return RoundNumber(matching.Count, describe);
        }

        if (string.IsNullOrWhiteSpace(summarizedField))
        {
            return EmptyValue(describe);
        }

        if (operation == "sum")
        {
            decimal sum = 0;
            foreach (var child in matching)
            {
                if (TryNumber(ChildValue(child, summarizedField), out var number))
                {
                    sum += number;
                }
            }

            return RoundNumber(sum, describe);
        }

        object best = null;
        foreach (var child in matching)
        {
            var value = ChildValue(child, summarizedField);
            if (IsBlank(value))
            {
                continue;
            }

            if (best == null || (operation == "min" ? Compare(value, best) < 0 : Compare(value, best) > 0))
            {
                best = value;
            }
        }

        if (best == null)
        {
            return null;
        }

        if (describe.getType() is DisplayType.DATE)
        {
            return AsDate(best);
        }

        if (describe.getType() is DisplayType.DATETIME)
        {
            return AsDatetime(best);
        }

        return TryNumber(best, out var extreme) ? RoundNumber(extreme, describe) : best;
    }

    private static List<SObject> LoadChildren(string childObject, string foreignKey, ID parentId, string summarizedField, List<RollupFilter> filters)
    {
        var selected = new List<string> { "Id", foreignKey };
        AddSelect(selected, summarizedField);
        foreach (var filter in filters)
        {
            AddSelect(selected, filter.FieldName);
        }
        var rows = Query("SELECT " + string.Join(", ", selected) + " FROM " + childObject) ?? new List<SObject>();
        if (rewind.Replaced != null)
        {
            var restored = new List<SObject>();
            foreach (var row in rows) if (row.Id == null || !rewind.Replaced.Contains(row.Id)) restored.add(row);
            restored.AddRange(rewind.Prior);
            rows = restored;
        }

        var matching = new List<SObject>();
        foreach (var row in rows)
        {
            if (SameId(row.GetStoredField(foreignKey) ?? row.Peek(foreignKey), parentId))
            {
                matching.Add(row);
            }
        }

        return matching;
    }

    private static List<SObject> Query(string query)
    {
        if (LocalDatabase.QueryHandler == null)
        {
            return new List<SObject>();
        }

        try
        {
            return LocalDatabase.QueryHandler(query, new Map<string, object>()) ?? new List<SObject>();
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static List<RollupFilter> ReadFilters(DescribeFieldResult describe)
    {
        var filters = new List<RollupFilter>();
        var encoded = describe.getSummaryFilters();
        if (!string.IsNullOrWhiteSpace(encoded))
        {
            foreach (var item in encoded.Split('\u001e'))
            {
                var parts = item.Split('\u001f');
                if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]))
                {
                    continue;
                }

                TrySplit(parts[0], out _, out var fieldName);
                filters.Add(new RollupFilter(fieldName, parts[1], parts.Length > 2 ? parts[2] : null));
            }

            return filters;
        }

        if (string.IsNullOrWhiteSpace(describe.getSummaryFilterField()) && string.IsNullOrWhiteSpace(describe.getSummaryFilterOperation()))
        {
            return filters;
        }

        TrySplit(describe.getSummaryFilterField(), out _, out var singleField);
        filters.Add(new RollupFilter(singleField, describe.getSummaryFilterOperation(), describe.getSummaryFilterValue()));
        return filters;
    }

    private static bool MatchesFilters(SObject child, List<RollupFilter> filters)
    {
        foreach (var filter in filters)
        {
            if (!MatchesFilter(child, filter))
            {
                return false;
            }
        }

        return true;
    }

    private static bool MatchesFilter(SObject child, RollupFilter filter)
    {
        if (string.IsNullOrWhiteSpace(filter.FieldName) || string.IsNullOrWhiteSpace(filter.Operation))
        {
            return false;
        }

        if (MatchesAny(child, filter) is { } listed) return listed;
        var actual = ChildValue(child, filter.FieldName);
        var operation = filter.Operation.Trim();
        if (string.Equals(operation, "equals", StringComparison.OrdinalIgnoreCase))
        {
            return EqualsFilter(actual, filter.Value);
        }

        if (string.Equals(operation, "notEqual", StringComparison.OrdinalIgnoreCase))
        {
            return !EqualsFilter(actual, filter.Value);
        }

        if (string.Equals(operation, "contains", StringComparison.OrdinalIgnoreCase))
        {
            return Text(actual).Contains(filter.Value ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(operation, "notContain", StringComparison.OrdinalIgnoreCase))
        {
            return !Text(actual).Contains(filter.Value ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        if (string.Equals(operation, "startsWith", StringComparison.OrdinalIgnoreCase))
        {
            return Text(actual).StartsWith(filter.Value ?? string.Empty, StringComparison.OrdinalIgnoreCase);
        }

        var compared = CompareFilter(actual, filter.Value);
        if (compared == null)
        {
            return false;
        }

        return operation.ToLowerInvariant() switch
        {
            "lessthan" => compared < 0,
            "greaterthan" => compared > 0,
            "lessorequal" => compared <= 0,
            "greaterorequal" => compared >= 0,
            _ => false
        };
    }

    private static int? CompareFilter(object actual, string expected)
    {
        if (IsBlank(actual) || string.IsNullOrWhiteSpace(expected))
        {
            return null;
        }

        if (TryNumber(actual, out var actualNumber) && decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out var expectedNumber))
        {
            return actualNumber.CompareTo(expectedNumber);
        }

        var actualDate = AsDatetime(actual) ?? AsDate(actual)?.toDatetime();
        var expectedDate = AsDatetime(expected) ?? AsDate(expected)?.toDatetime();
        if (actualDate != null && expectedDate != null)
        {
            return actualDate.getTime().CompareTo(expectedDate.getTime());
        }

        return string.Compare(Text(actual), expected, StringComparison.OrdinalIgnoreCase);
    }

    private static string Text(object value) =>
        value == null ? string.Empty : Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;

    private readonly record struct RollupFilter(string FieldName, string Operation, string Value);

    private static bool EqualsFilter(object actual, string expected)
    {
        if (actual == null)
        {
            return string.IsNullOrWhiteSpace(expected);
        }

        if (actual is bool flag)
        {
            return bool.TryParse(expected, out var parsed) && flag == parsed
                || string.Equals(flag ? "true" : "false", expected, StringComparison.OrdinalIgnoreCase);
        }

        if (TryNumber(actual, out var actualNumber) && decimal.TryParse(expected, NumberStyles.Number, CultureInfo.InvariantCulture, out var expectedNumber))
        {
            return actualNumber == expectedNumber;
        }

        return string.Equals(Convert.ToString(actual, CultureInfo.InvariantCulture), expected ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private static object ChildValue(SObject child, string fieldName)
    {
        if (child == null || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        var describe = Describe(child.ApiName, fieldName);
        if (describe?.isCalculated() == true)
        {
            return FormulaRuntime.Read(child, describe.getName());
        }

        return child.GetStoredField(fieldName) ?? child.Peek(fieldName);
    }

    private static object EmptyValue(DescribeFieldResult describe)
    {
        var operation = (describe.getSummaryOperation() ?? string.Empty).Trim().ToLowerInvariant();
        return operation is "count" or "sum" ? RoundNumber(0, describe) : null;
    }

    private static object RoundNumber(decimal number, DescribeFieldResult describe)
    {
        if (describe.InternalScale > 0)
        {
            number = global::System.Math.Round(number, describe.InternalScale, global::System.MidpointRounding.AwayFromZero);
        }

        return number;
    }

    private static bool TryNumber(object value, out decimal number)
    {
        number = 0;
        if (value == null)
        {
            return false;
        }

        if (value is decimal already)
        {
            number = already;
            return true;
        }

        if (value is int or long or double or float)
        {
            number = Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            return true;
        }

        return decimal.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Number, CultureInfo.InvariantCulture, out number);
    }

    private static bool IsBlank(object value) =>
        value == null || (value is string text && string.IsNullOrWhiteSpace(text));

    private static int Compare(object left, object right)
    {
        if (TryNumber(left, out var leftNumber) && TryNumber(right, out var rightNumber))
        {
            return leftNumber.CompareTo(rightNumber);
        }

        var leftDate = AsDatetime(left) ?? AsDate(left)?.toDatetime();
        var rightDate = AsDatetime(right) ?? AsDate(right)?.toDatetime();
        if (leftDate != null && rightDate != null)
        {
            return leftDate.getTime().CompareTo(rightDate.getTime());
        }

        return string.Compare(Convert.ToString(left, CultureInfo.InvariantCulture), Convert.ToString(right, CultureInfo.InvariantCulture), StringComparison.OrdinalIgnoreCase);
    }

    private static Date AsDate(object value)
    {
        if (value is Date date)
        {
            return date;
        }

        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : Date.valueOf(text.Length >= 10 ? text.Substring(0, 10) : text);
    }

    private static Datetime AsDatetime(object value)
    {
        if (value is Datetime datetime)
        {
            return datetime;
        }

        if (value is Date date)
        {
            return date.toDatetime();
        }

        var text = Convert.ToString(value, CultureInfo.InvariantCulture);
        return string.IsNullOrWhiteSpace(text) ? null : Datetime.valueOf(text);
    }

    private static bool SameId(object raw, ID parentId)
    {
        var text = raw is ID id ? id.ToString() : Convert.ToString(raw, CultureInfo.InvariantCulture);
        var parent = parentId?.ToString();
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(parent))
        {
            return false;
        }

        if (string.Equals(text, parent, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return text.Length >= 15 && parent.Length >= 15 && string.Equals(text.Substring(0, 15), parent.Substring(0, 15), StringComparison.OrdinalIgnoreCase);
    }

    private static void AddSelect(List<string> selected, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(fieldName))
        {
            return;
        }

        foreach (var existing in selected)
        {
            if (string.Equals(existing, fieldName, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
        }

        selected.Add(fieldName);
    }

    private static bool TrySplit(string qualified, out string objectName, out string fieldName)
    {
        objectName = null;
        fieldName = null;
        if (string.IsNullOrWhiteSpace(qualified))
        {
            return false;
        }

        var dot = qualified.LastIndexOf('.');
        if (dot <= 0 || dot == qualified.Length - 1)
        {
            fieldName = qualified;
            return true;
        }

        objectName = qualified.Substring(0, dot);
        fieldName = qualified.Substring(dot + 1);
        return true;
    }

    private static DescribeFieldResult Describe(string objectName, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(objectName) || string.IsNullOrWhiteSpace(fieldName))
        {
            return null;
        }

        return SchemaCatalog.GetType(objectName)?.getDescribe()?.fields?.getMap()?.get(fieldName)?.getDescribe();
    }
}
