namespace Apex.System;

public static partial class Test
{
    public static void setContinuationResponse(string requestLabel, HttpResponse mockResponse) => Continuation.Responses[requestLabel ?? throw new NullPointerException("Null label")] = mockResponse ?? throw new NullPointerException("Null response");
}

public partial class System
{
    public static Version requestVersion() => new(1, 0);
}

public static partial class Math
{
    public static double rint(double value) => global::System.Math.Round(value, MidpointRounding.ToEven);
    public static double rint(decimal value) => rint((double)value);
}

public static partial class ApexMath
{
    public static double rint(double value) => Math.rint(value);
    public static double rint(decimal value) => Math.rint(value);
    public static double rint(ApexInteger a) => Math.rint((double)ApexInteger.V(a));
    public static double rint(ApexLong a) => Math.rint((double)ApexLong.V(a));
    public static double rint(ApexDouble a) => Math.rint(ApexDouble.V(a));
    public static double rint(ApexDecimal a) => Math.rint(ApexDecimal.V(a));
}
