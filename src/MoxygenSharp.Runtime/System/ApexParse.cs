namespace Apex.System;

// valueOf conversions as user Apex sees them: a null argument is an error.
public static class ApexParse
{
    private static T Need<T>(T value) where T : class => value ?? throw new NullPointerException("Argument cannot be null.");

    public static decimal Decimal(object value) => Wide19CCompat.Decimal(Need(value));
    public static int Integer(string value) => Wide19CCompat.Integer(Need(value));
    public static int Integer(object value) => Wide19CCompat.Integer(value);
    // The Object overloads of Integer.valueOf and Double.valueOf return null for null.
    public static ApexInteger IntegerOrNull(object value) => ApexBoxing.Unbox(value) is null ? null : Integer(value);
    public static ApexDouble DoubleOrNull(object value) => ApexBoxing.Unbox(value) is null ? null : Double(value);
    public static long Long(object value) => Wide19CCompat.Long(Need(value));
    public static ApexDecimal DecimalOrNull(object value) => ApexBoxing.Unbox(value) is null ? null : Decimal(value);
    public static double Double(string value) => Wide19CCompat.Double(Need(value));
    public static double Double(object value) => Wide19CCompat.Double(value);
    public static bool Boolean(object value) => ApexBoxing.Unbox(Need(value)) is var raw && (raw is bool b ? b : string.Equals(Convert.ToString(raw), "true", StringComparison.OrdinalIgnoreCase));
    public static Date Date(string value) => Wide14MCompat.DateValue(Need(value));
    public static Date Date(object value) => Wide14MCompat.DateValue(value);
    public static Datetime Datetime(object value) => global::Apex.System.Datetime.valueOf(value);
    public static Datetime Datetime(string value) => global::Apex.System.Datetime.valueOf(Need(value));
}
