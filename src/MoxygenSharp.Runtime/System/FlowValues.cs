using System.Globalization;
using System.Reflection;
using System.Text.RegularExpressions;
using ClrType = System.Type;

namespace Apex.System;

// Value conversion, comparison and condition logic shared by the flow engine.
internal static class FlowValues
{
    internal static bool IsNumber(object value) => ApexBoxing.Unbox(value) is decimal or int or long or double or float or short;

    internal static decimal Number(object value) => ApexBoxing.Unbox(value) switch
    {
        null => 0m,
        string { Length: 0 } => 0m,
        bool flag => flag ? 1m : 0m,
        _ => Convert.ToDecimal(ApexBoxing.Unbox(value), CultureInfo.InvariantCulture)
    };

    internal static string Text(object value) => ApexBoxing.Unbox(value) switch
    {
        null => null,
        string text => text,
        bool flag => flag ? "true" : "false",
        decimal number => number.ToString("0.############################", CultureInfo.InvariantCulture),
        IList list => "[" + string.Join(",", list.Cast<object>().Select(Text)) + "]",
        _ => Convert.ToString(ApexBoxing.Unbox(value), CultureInfo.InvariantCulture)
    };

    internal static bool Bool(object value) => ApexBoxing.Unbox(value) switch
    {
        null => false,
        bool flag => flag,
        string text => string.Equals(text.Trim(), "true", StringComparison.OrdinalIgnoreCase),
        _ => IsNumber(value) && Number(value) != 0
    };

    internal static DisplayType Display(string dataType) => dataType switch
    {
        "Number" => DisplayType.DOUBLE,
        "Currency" => DisplayType.CURRENCY,
        "Boolean" => DisplayType.BOOLEAN,
        "Date" => DisplayType.DATE,
        "DateTime" => DisplayType.DATETIME,
        "Time" => DisplayType.TIME,
        "Picklist" => DisplayType.PICKLIST,
        "Multipicklist" => DisplayType.MULTIPICKLIST,
        _ => DisplayType.STRING
    };

    internal static DisplayType Infer(object value) => ApexBoxing.Unbox(value) switch
    {
        bool => DisplayType.BOOLEAN,
        Date => DisplayType.DATE,
        Datetime => DisplayType.DATETIME,
        Time => DisplayType.TIME,
        ID => DisplayType.ID,
        _ => IsNumber(value) ? DisplayType.DOUBLE : DisplayType.STRING
    };

    internal static bool IsNumeric(DisplayType type) =>
        type is DisplayType.DOUBLE or DisplayType.INTEGER or DisplayType.LONG or DisplayType.CURRENCY or DisplayType.PERCENT;

    internal static Datetime ParseDatetime(string text) =>
        new(DateTime.Parse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal));

    internal static object Coerce(object value, DisplayType type)
    {
        value = ApexBoxing.Unbox(value);
        if (value == null)
        {
            return null;
        }

        var blank = value is string s && string.IsNullOrWhiteSpace(s);
        switch (type)
        {
            case DisplayType.BOOLEAN:
                return Bool(value);
            case DisplayType.DOUBLE or DisplayType.CURRENCY or DisplayType.PERCENT or DisplayType.LONG:
                return blank ? null : Number(value);
            case DisplayType.INTEGER:
                return blank ? null : (int)Number(value);
            case DisplayType.DATE:
                return blank ? null : Date.valueOf(value);
            case DisplayType.DATETIME:
                return blank ? null : value switch
                {
                    Datetime => value,
                    Date date => date.toDatetime(),
                    _ => ParseDatetime(Text(value))
                };
            case DisplayType.TIME:
                if (value is Time || blank) return blank ? null : value;
                var span = TimeSpan.Parse(Text(value).TrimEnd('Z'), CultureInfo.InvariantCulture);
                return Time.newInstance(span.Hours, span.Minutes, span.Seconds, span.Milliseconds);
            case DisplayType.ID or DisplayType.REFERENCE:
                return blank ? null : value as ID ?? ID.valueOf(Text(value));
            case DisplayType.ANYTYPE or DisplayType.BASE64 or DisplayType.ADDRESS or DisplayType.LOCATION or DisplayType.COMPLEXVALUE:
                return value;
            default:
                return Text(value);
        }
    }

    internal static object Copy(object value) => ApexBoxing.Unbox(value) switch
    {
        SObject record => Clone(record),
        IList list => new List<object>(list.Cast<object>().Select(Copy)),
        _ => ApexBoxing.Unbox(value)
    };

    internal static SObject Clone(SObject record) => record == null ? null : (SObject)record.clone(true, true, true, false);

    internal static SObject Find(object id)
    {
        try
        {
            var key = id as ID ?? (id is string { Length: 15 or 18 } text ? ID.valueOf(text) : null);
            return key == null ? null : LocalDatabase.GetById(key);
        }
        catch (global::System.Exception)
        {
            // Moxygen DataStore.getById throws when that SObject type has no rows yet.
            return null;
        }
    }

    internal static object ReadField(SObject record, string field)
    {
        if (record == null)
        {
            return null;
        }

        var value = record.get(field);
        if (value == null && FormulaRuntime.FlowField(record.ApiName, field)?.getType() == DisplayType.BOOLEAN)
        {
            return false;
        }

        return value;
    }

    internal static void WriteField(SObject record, string field, object value)
    {
        var describe = FormulaRuntime.FlowField(record.ApiName, field);
        if (describe == null)
        {
            throw new FlowException("The field " + field + " doesn't exist on " + record.ApiName + ".");
        }

        var converted = Coerce(value, describe.getType());
        record.put(describe.getName(), converted is "" ? null : converted);
    }

    private static bool Blank(object value) => value == null || value is string { Length: 0 };

    private static void Align(ref object left, ref object right)
    {
        if (left is ID || right is ID)
        {
            left = left is string { Length: 15 or 18 } a ? ID.valueOf(a).ToString() : Text(left);
            right = right is string { Length: 15 or 18 } b ? ID.valueOf(b).ToString() : Text(right);
            return;
        }

        if (left == null || right == null || left.GetType() == right.GetType())
        {
            return;
        }

        if (left is Datetime && right is Date d1) right = d1.toDatetime();
        else if (right is Datetime && left is Date d2) left = d2.toDatetime();
        else if (left is not string) right = Coerce(right, Infer(left));
        else if (right is not string) left = Coerce(left, Infer(right));
    }

    internal static bool Same(object left, object right, bool ignoreCase)
    {
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        if (Blank(left) || Blank(right))
        {
            if (left is bool || right is bool)
            {
                return Bool(left) == Bool(right);
            }

            return Blank(left) && Blank(right);
        }

        if (left is SObject || right is SObject || left is IList || right is IList)
        {
            if (left is SObject a && right is SObject b)
            {
                return ReferenceEquals(a, b) || (a.Id != null && a.Id == b.Id);
            }

            return ReferenceEquals(left, right);
        }

        if (IsNumber(left) && IsNumber(right))
        {
            return Number(left) == Number(right);
        }

        Align(ref left, ref right);
        if (left is string x && right is string y)
        {
            return string.Equals(x, y, ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
        }

        return Equals(left, right);
    }

    internal static int Compare(object left, object right, bool ignoreCase)
    {
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        if (IsNumber(left) && IsNumber(right))
        {
            return Number(left).CompareTo(Number(right));
        }

        Align(ref left, ref right);
        return (left, right) switch
        {
            (Date a, Date b) => a.CompareTo(b),
            (Datetime a, Datetime b) => a.CompareTo(b),
            (Time a, Time b) => string.CompareOrdinal(a.toString(), b.toString()),
            (bool a, bool b) => a.CompareTo(b),
            _ => string.Compare(Text(left), Text(right), ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)
        };
    }

    internal static bool Test(string op, object left, object right, bool ignoreCase)
    {
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        var comparison = ignoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        switch (op)
        {
            case "EqualTo": return Same(left, right, ignoreCase);
            case "NotEqualTo": return !Same(left, right, ignoreCase);
            case "GreaterThan": return Ordered(left, right) && Compare(left, right, ignoreCase) > 0;
            case "LessThan": return Ordered(left, right) && Compare(left, right, ignoreCase) < 0;
            case "GreaterThanOrEqualTo": return Ordered(left, right) && Compare(left, right, ignoreCase) >= 0;
            case "LessThanOrEqualTo": return Ordered(left, right) && Compare(left, right, ignoreCase) <= 0;
            case "StartsWith": return left != null && (Text(left)).StartsWith(Text(right) ?? "", comparison);
            case "EndsWith": return left != null && (Text(left)).EndsWith(Text(right) ?? "", comparison);
            case "Contains":
                return left is IList items
                    ? items.Cast<object>().Any(item => Same(item, right, ignoreCase))
                    : left != null && Text(left).Contains(Text(right) ?? "", comparison);
            case "IsNull": return (left == null) == (right == null || Bool(right));
            case "IsEmpty": return (left is not IList list || list.Count == 0) == (right == null || Bool(right));
            case "IsBlank": return (left == null || string.IsNullOrWhiteSpace(Text(left))) == (right == null || Bool(right));
            case "In": return right is IList set && set.Cast<object>().Any(item => Same(left, item, ignoreCase));
            case "NotIn": return right is not IList excluded || !excluded.Cast<object>().Any(item => Same(left, item, ignoreCase));
            default: throw new FlowException("The flow operator " + op + " isn't supported.");
        }
    }

    private static bool Ordered(object left, object right) => !Blank(left) && !Blank(right);

    internal static bool Logic(string logic, int count, Func<int, bool> test)
    {
        if (count == 0)
        {
            return true;
        }

        var mode = (logic ?? "and").Trim();
        if (mode.Length == 0 || mode.Equals("and", StringComparison.OrdinalIgnoreCase))
        {
            return Enumerable.Range(0, count).All(test);
        }

        if (mode.Equals("or", StringComparison.OrdinalIgnoreCase))
        {
            return Enumerable.Range(0, count).Any(test);
        }

        var tokens = Regex.Matches(mode, @"\d+|[A-Za-z]+|[()]").Select(m => m.Value.ToUpperInvariant()).ToArray();
        var position = 0;
        string Peek() => position < tokens.Length ? tokens[position] : null;

        bool Or()
        {
            var result = And();
            while (Peek() == "OR")
            {
                position++;
                result |= And();
            }

            return result;
        }

        bool And()
        {
            var result = Term();
            while (Peek() == "AND")
            {
                position++;
                result &= Term();
            }

            return result;
        }

        bool Term()
        {
            var token = Peek() ?? throw new FlowException("Invalid condition logic: " + logic);
            position++;
            if (token == "NOT") return !Term();
            if (token == "(")
            {
                var inner = Or();
                position++;
                return inner;
            }

            if (!int.TryParse(token, out var index) || index < 1 || index > count)
            {
                throw new FlowException("Invalid condition logic: " + logic);
            }

            return test(index - 1);
        }

        return Or();
    }

    internal static ClrType ElementType(ClrType type) =>
        type.IsGenericType && typeof(IList).IsAssignableFrom(type) ? type.GetGenericArguments()[0] : null;

    internal static object ToClr(object value, ClrType type)
    {
        value = ApexBoxing.Unbox(value);
        if (ApexBoxing.Underlying(type) is { } raw) return ApexBoxing.Wrap(ToClr(value, raw), type);
        var target = Nullable.GetUnderlyingType(type) ?? type;
        if (value == null)
        {
            return target.IsValueType && target == type ? Activator.CreateInstance(target) : null;
        }

        var element = ElementType(target);
        if (element != null && value is IList source)
        {
            if (target.IsInstanceOfType(value) && element != typeof(object) && value.GetType() == target)
            {
                return value;
            }

            var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(element));
            foreach (var item in source)
            {
                list.Add(ToClr(item, element));
            }

            return list;
        }

        if (target.IsInstanceOfType(value))
        {
            return value;
        }

        if (target == typeof(string)) return Text(value);
        if (target == typeof(ID)) return Coerce(value, DisplayType.ID);
        if (target == typeof(Date)) return Coerce(value, DisplayType.DATE);
        if (target == typeof(Datetime)) return Coerce(value, DisplayType.DATETIME);
        if (target == typeof(Time)) return Coerce(value, DisplayType.TIME);
        if (target == typeof(bool)) return Bool(value);
        if (target.IsPrimitive || target == typeof(decimal)) return Convert.ChangeType(Number(value), target, CultureInfo.InvariantCulture);
        throw new TypeException("Invalid conversion from runtime type " + value.GetType().Name + " to " + target.Name);
    }

    internal static object FromClr(object value) => ApexBoxing.Unbox(value) switch
    {
        null => null,
        IList list => new List<object>(list.Cast<object>().Select(FromClr)),
        SObject record => Clone(record),
        _ => IsNumber(value) ? Number(value) : ApexBoxing.Unbox(value)
    };

    internal const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.IgnoreCase;

    internal static object GetMember(object target, string name)
    {
        var type = target.GetType();
        var field = type.GetField(name, Members);
        if (field != null) return FromClr(field.GetValue(target));
        var property = type.GetProperty(name, Members) ?? throw new FlowException("The field " + name + " doesn't exist on " + type.Name + ".");
        return FromClr(property.GetValue(target));
    }

    internal static ClrType MemberType(ClrType type, string name) =>
        type.GetField(name, Members)?.FieldType ?? type.GetProperty(name, Members)?.PropertyType;

    internal static void SetMember(object target, string name, object value)
    {
        var type = target.GetType();
        var field = type.GetField(name, Members);
        if (field != null)
        {
            field.SetValue(target, ToClr(value, field.FieldType));
            return;
        }

        var property = type.GetProperty(name, Members) ?? throw new FlowException("The field " + name + " doesn't exist on " + type.Name + ".");
        property.SetValue(target, ToClr(value, property.PropertyType));
    }
}
