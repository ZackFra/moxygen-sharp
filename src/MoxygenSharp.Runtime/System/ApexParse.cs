namespace Apex.System;

// valueOf conversions as user Apex sees them: a null argument is an error.
public static class ApexParse
{
    private static T Need<T>(T value) where T : class => value ?? throw new NullPointerException("Argument cannot be null.");

    public static decimal Decimal(object value) => global::Apex.System.Decimal.valueOf(Need(value));
    public static int Integer(string value) => global::Apex.System.Integer.valueOf(Need(value));
    public static int Integer(object value) => global::Apex.System.Integer.valueOf(value);
    public static long Long(object value) => global::Apex.System.Long.valueOf(Need(value));
    public static double Double(string value) => global::Apex.System.Double.valueOf(Need(value));
    public static double Double(object value) => global::Apex.System.Double.valueOf(value);
    public static bool Boolean(object value) => ApexBoxing.Unbox(Need(value)) is var raw && (raw is bool b ? b : string.Equals(Convert.ToString(raw), "true", StringComparison.OrdinalIgnoreCase));
    public static Date Date(string value) => global::Apex.System.Date.valueOf(Need(value));
    public static Date Date(object value) => global::Apex.System.Date.valueOf(value);
    public static Datetime Datetime(object value) => global::Apex.System.Datetime.valueOf(value);
    public static Datetime Datetime(string value) => global::Apex.System.Datetime.valueOf(Need(value));
}
