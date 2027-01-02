namespace Apex.System;

public static partial class Math
{
    public static readonly ApexDecimal PI = DoubleDecimal.From(global::System.Math.PI);
    public static readonly ApexDecimal E = DoubleDecimal.From(global::System.Math.E);
    public static double sinh(double value) => global::System.Math.Sinh(value);
    public static double cosh(double value) => global::System.Math.Cosh(value);
    public static double tanh(double value) => global::System.Math.Tanh(value);
    public static double sqrt(decimal value) => sqrt((double)value);
    public static double log(decimal value) => log((double)value);
    public static double log10(decimal value) => log10((double)value);
    public static double exp(decimal value) => exp((double)value);
    public static double cbrt(decimal value) => cbrt((double)value);
    public static double sin(decimal value) => sin((double)value);
    public static double cos(decimal value) => cos((double)value);
    public static double tan(decimal value) => tan((double)value);
    public static double asin(decimal value) => asin((double)value);
    public static double acos(decimal value) => acos((double)value);
    public static double atan(decimal value) => atan((double)value);
    public static double sinh(decimal value) => sinh((double)value);
    public static double cosh(decimal value) => cosh((double)value);
    public static double tanh(decimal value) => tanh((double)value);
}

public static partial class ApexMath
{
    public static readonly ApexDecimal PI = DoubleDecimal.From(global::System.Math.PI);
    public static readonly ApexDecimal E = DoubleDecimal.From(global::System.Math.E);
    public static double sinh(double value) => Math.sinh(value);
    public static double sinh(ApexInteger a) => Math.sinh((double)Wide19CCompat.A(a));
    public static double sinh(ApexLong a) => Math.sinh((double)Wide19CCompat.A(a));
    public static double sinh(ApexDouble a) => Math.sinh(Wide19CCompat.A(a));
    public static double cosh(double value) => Math.cosh(value);
    public static double cosh(ApexInteger a) => Math.cosh((double)Wide19CCompat.A(a));
    public static double cosh(ApexLong a) => Math.cosh((double)Wide19CCompat.A(a));
    public static double cosh(ApexDouble a) => Math.cosh(Wide19CCompat.A(a));
    public static double tanh(double value) => Math.tanh(value);
    public static double tanh(ApexInteger a) => Math.tanh((double)Wide19CCompat.A(a));
    public static double tanh(ApexLong a) => Math.tanh((double)Wide19CCompat.A(a));
    public static double tanh(ApexDouble a) => Math.tanh(Wide19CCompat.A(a));
    public static double sqrt(decimal value) => Math.sqrt((double)value);
    public static double sqrt(decimal? value) => Math.sqrt((double)Wide19CCompat.A(value));
    public static double sqrt(ApexDecimal a) => Math.sqrt((double)Wide19CCompat.A(a));
    public static double log(decimal value) => Math.log((double)value);
    public static double log(decimal? value) => Math.log((double)Wide19CCompat.A(value));
    public static double log(ApexDecimal a) => Math.log((double)Wide19CCompat.A(a));
    public static double log10(decimal value) => Math.log10((double)value);
    public static double log10(decimal? value) => Math.log10((double)Wide19CCompat.A(value));
    public static double log10(ApexDecimal a) => Math.log10((double)Wide19CCompat.A(a));
    public static double exp(decimal value) => Math.exp((double)value);
    public static double exp(decimal? value) => Math.exp((double)Wide19CCompat.A(value));
    public static double exp(ApexDecimal a) => Math.exp((double)Wide19CCompat.A(a));
    public static double cbrt(decimal value) => Math.cbrt((double)value);
    public static double cbrt(decimal? value) => Math.cbrt((double)Wide19CCompat.A(value));
    public static double cbrt(ApexDecimal a) => Math.cbrt((double)Wide19CCompat.A(a));
    public static double sin(decimal value) => Math.sin((double)value);
    public static double sin(decimal? value) => Math.sin((double)Wide19CCompat.A(value));
    public static double sin(ApexDecimal a) => Math.sin((double)Wide19CCompat.A(a));
    public static double cos(decimal value) => Math.cos((double)value);
    public static double cos(decimal? value) => Math.cos((double)Wide19CCompat.A(value));
    public static double cos(ApexDecimal a) => Math.cos((double)Wide19CCompat.A(a));
    public static double tan(decimal value) => Math.tan((double)value);
    public static double tan(decimal? value) => Math.tan((double)Wide19CCompat.A(value));
    public static double tan(ApexDecimal a) => Math.tan((double)Wide19CCompat.A(a));
    public static double asin(decimal value) => Math.asin((double)value);
    public static double asin(decimal? value) => Math.asin((double)Wide19CCompat.A(value));
    public static double asin(ApexDecimal a) => Math.asin((double)Wide19CCompat.A(a));
    public static double acos(decimal value) => Math.acos((double)value);
    public static double acos(decimal? value) => Math.acos((double)Wide19CCompat.A(value));
    public static double acos(ApexDecimal a) => Math.acos((double)Wide19CCompat.A(a));
    public static double atan(decimal value) => Math.atan((double)value);
    public static double atan(decimal? value) => Math.atan((double)Wide19CCompat.A(value));
    public static double atan(ApexDecimal a) => Math.atan((double)Wide19CCompat.A(a));
    public static double sinh(decimal value) => Math.sinh((double)value);
    public static double sinh(decimal? value) => Math.sinh((double)Wide19CCompat.A(value));
    public static double sinh(ApexDecimal a) => Math.sinh((double)Wide19CCompat.A(a));
    public static double cosh(decimal value) => Math.cosh((double)value);
    public static double cosh(decimal? value) => Math.cosh((double)Wide19CCompat.A(value));
    public static double cosh(ApexDecimal a) => Math.cosh((double)Wide19CCompat.A(a));
    public static double tanh(decimal value) => Math.tanh((double)value);
    public static double tanh(decimal? value) => Math.tanh((double)Wide19CCompat.A(value));
    public static double tanh(ApexDecimal a) => Math.tanh((double)Wide19CCompat.A(a));
    public static int mod(int? a, int b) => Math.mod(ApexBoxing.V(a), b);
    public static int mod(int a, int? b) => Math.mod(a, ApexBoxing.V(b));
}
