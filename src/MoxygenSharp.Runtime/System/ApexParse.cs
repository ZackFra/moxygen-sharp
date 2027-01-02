namespace Apex.System;

// valueOf conversions as user Apex sees them: a null argument is an error.
public static class ApexParse
{
    private static T Need<T>(T value) where T : class => value ?? throw new NullPointerException("Argument cannot be null.");

    // Unlike .NET, Apex rejects surrounding whitespace and digit grouping.
    private static T Strict<T>(T value, string kind)
    {
        if (value is string text && (text.Length > 0 && (char.IsWhiteSpace(text[0]) || char.IsWhiteSpace(text[^1])) || text.Contains(',')))
            throw new TypeException("Invalid " + kind + ": " + text);
        return value;
    }

    public static decimal Decimal(object value) => global::Apex.System.Decimal.valueOf(Strict(Need(value), "decimal"));
    public static int Integer(string value) => global::Apex.System.Integer.valueOf(Strict(Need(value), "integer"));
    public static int Integer(object value) => global::Apex.System.Integer.valueOf(OrgCCompat.Whole(Strict(value, "integer")));
    // The Object overloads of Integer.valueOf and Double.valueOf return null for null.
    public static ApexInteger IntegerOrNull(object value) => ApexBoxing.Unbox(value) is null ? null : Integer(value);
    public static ApexDouble DoubleOrNull(object value) => ApexBoxing.Unbox(value) is null ? null : Double(value);
    public static long Long(object value) => global::Apex.System.Long.valueOf(OrgCCompat.Whole(Strict(Need(value), "long")));
    public static double Double(string value) => global::Apex.System.Double.valueOf(Need(value));
    public static double Double(object value) => global::Apex.System.Double.valueOf(value);
    public static bool Boolean(object value) => ApexBoxing.Unbox(Need(value)) is var raw && (raw is bool b ? b : string.Equals(Convert.ToString(raw), "true", StringComparison.OrdinalIgnoreCase));
    public static Date Date(string value) => global::Apex.System.Date.valueOf(Need(value));
    public static Date Date(object value) => global::Apex.System.Date.valueOf(value);
    public static Datetime Datetime(object value) => global::Apex.System.Datetime.valueOf(value);
    public static Datetime Datetime(string value) => global::Apex.System.Datetime.valueOf(Need(value));
}
