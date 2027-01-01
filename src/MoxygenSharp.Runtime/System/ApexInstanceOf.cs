using System.Text.RegularExpressions;

namespace Apex.System;

// Apex instanceof accepts values that widen implicitly to the tested type.
public static class ApexInstanceOf
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ012345";
    private static readonly Regex IdShape = new("^[a-zA-Z0-9]{5}0[a-zA-Z0-9]{9}([a-zA-Z0-9]{3})?$", RegexOptions.Compiled);

    public static bool IsLong(object value) => ApexBoxing.Unbox(value) is int or long;
    public static bool IsDecimal(object value) => ApexBoxing.Unbox(value) is int or long or decimal or double;
    public static bool IsDouble(object value) => IsDecimal(value);
    public static bool IsDatetime(object value) => value is Datetime or Date;
    public static bool IsId(object value) => value is ID || (value is string text && LooksLikeId(text));

    public static Datetime ToDatetime(object value) => value is Date date ? (Datetime)date : (Datetime)value;
    public static ID ToId(object value) => value is string text ? (ID)text : (ID)value;

    private static bool LooksLikeId(string text)
    {
        if (!IdShape.IsMatch(text)) return false;
        if (text.Length == 15) return true;
        for (var block = 0; block < 3; block++)
        {
            var bits = 0;
            for (var i = 0; i < 5; i++) if (char.IsUpper(text[block * 5 + i])) bits |= 1 << i;
            if (char.ToUpperInvariant(text[15 + block]) != Alphabet[bits]) return false;
        }
        return true;
    }

    // Concatenating null with a string yields the text "null".
    public static string Text(object value) => value == null ? "null" : ApexBoxing.Unbox(value) switch
    {
        bool b => b ? "true" : "false",
        string s => s,
        _ => value.ToString()
    };
}

internal interface IKeyComparerSource { bool IgnoresCase { get; } }

public partial class Map<TKey, TValue> : IKeyComparerSource
{
    bool IKeyComparerSource.IgnoresCase => ReferenceEquals(Comparer, StringComparer.OrdinalIgnoreCase);
}
