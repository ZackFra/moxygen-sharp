using System.Text.RegularExpressions;

namespace Apex.System;

// Apex instanceof accepts values that widen implicitly to the tested type.
public static class ApexInstanceOf
{
    private static readonly Regex IdShape = new("^[a-zA-Z0-9]{5}0[a-zA-Z0-9]{9}([a-zA-Z0-9]{3})?$", RegexOptions.Compiled);

    public static bool IsLong(object value) => ApexBoxing.Unbox(value) is int or long;
    public static bool IsDecimal(object value) => ApexBoxing.Unbox(value) is int or long or decimal or double;
    public static bool IsDouble(object value) => IsDecimal(value);
    public static bool IsDatetime(object value) => value is Datetime or Date;
    public static bool IsId(object value) => value is ID || (value is string text && LooksLikeId(text));

    public static bool IsString(object value) => value is string or ID;

    public static Datetime ToDatetime(object value) => value is Date date ? (Datetime)date : (Datetime)Wide10ACompat.Original(value);
    public static ID ToId(object value) => value is string text ? (ID)text : (ID)Wide10ACompat.Original(value);

    // The org accepts any alphanumeric suffix on an 18 character Id.
    private static bool LooksLikeId(string text) => IdShape.IsMatch(text);

    // Concatenating null with a string yields the text "null".
    public static string Text(object value) => value == null ? "null" : ApexBoxing.Unbox(value) switch
    {
        bool b => b ? "true" : "false",
        string s => s,
        double d => DoubleFormat.Text(d),
        decimal m => Wide15ADecimal.TextOf(value) ?? DoubleDecimal.Text(m),
        Date day => day + " 00:00:00",
        SObject or Exception or AggregateResult or System.AccessLevel => ApexText.Format(value),
        _ => value.ToString()
    };
}

internal interface IKeyComparerSource { bool IgnoresCase { get; } }

public partial class Map<TKey, TValue> : IKeyComparerSource
{
    bool IKeyComparerSource.IgnoresCase => ReferenceEquals(Comparer, StringComparer.OrdinalIgnoreCase) || ReferenceEquals(Comparer, ProjectNamespace.Comparer);
}
