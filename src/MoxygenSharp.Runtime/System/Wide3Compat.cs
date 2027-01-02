namespace Apex.System;

public static class ApexUnboxValue
{
    public static ApexDecimal ToDecimal(object value) => Apex.ApexSharp.Extensions.ApexUnbox.ToDecimal(value);
    public static ApexInteger ToInt(object value) => Apex.ApexSharp.Extensions.ApexUnbox.ToInt(value);
}

public static partial class ApexMath
{
    public static double atan2(ApexDecimal a, ApexDecimal b) => Math.atan2((double)ApexDecimal.V(a), (double)ApexDecimal.V(b));
    public static double atan2(decimal a, decimal b) => Math.atan2((double)a, (double)b);
    public static double pow(ApexDecimal a, ApexDecimal b) => Math.pow((double)ApexDecimal.V(a), (double)ApexDecimal.V(b));
    public static double pow(decimal a, decimal b) => Math.pow((double)a, (double)b);
}
