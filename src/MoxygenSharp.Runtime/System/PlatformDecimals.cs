using System.Globalization;
using System.Numerics;
using Apex.System;

namespace Apex.System
{
    // Exact decimal rounding with java.math.RoundingMode semantics, which Apex follows.
    internal static class DecimalMath
    {
        private const int MaxScale = 28;

        internal static decimal Parse(object value)
        {
            if (value is string text)
            {
                if (decimal.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return parsed;
                if (decimal.TryParse(text, NumberStyles.Number, CultureInfo.CurrentCulture, out parsed)) return parsed;
                throw new TypeException("Invalid decimal: " + text);
            }

            try { return value is double d ? DoubleDecimal.From(d) : Convert.ToDecimal(value); }
            catch (global::System.Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                throw new TypeException("Invalid decimal: " + value);
            }
        }

        internal static T ParseNumber<T>(Func<T> parse, string kind, object value)
        {
            try { return parse(); }
            catch (global::System.Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
            {
                throw new TypeException("Invalid " + kind + ": " + value);
            }
        }

        internal static decimal SetScale(decimal value, int scale, RoundingMode mode) => mode == RoundingMode.UNNECESSARY && Divide(value, 1m, scale, RoundingMode.DOWN) != value ? throw new MathException("Scale insufficient") : Divide(value, 1m, scale, mode);

        internal static decimal Divide(decimal value, decimal divisor, int scale, RoundingMode mode)
        {
            if (divisor == 0m) throw new MathException("Divide by 0");
            var (num, numScale) = Unscale(value);
            var (den, denScale) = Unscale(divisor);
            var negative = num.Sign * den.Sign < 0;
            num = BigInteger.Abs(num);
            den = BigInteger.Abs(den);
            var shift = scale + denScale - numScale;
            if (shift >= 0) num *= BigInteger.Pow(10, shift);
            else den *= BigInteger.Pow(10, -shift);

            var quotient = BigInteger.DivRem(num, den, out var remainder);
            if (!remainder.IsZero && Increment(mode, negative, quotient, (remainder * 2).CompareTo(den))) quotient += 1;

            if (scale < 0)
            {
                quotient *= BigInteger.Pow(10, -scale);
                scale = 0;
            }

            return Compose(negative ? -quotient : quotient, scale);
        }

        private static bool Increment(RoundingMode mode, bool negative, BigInteger quotient, int half) => mode switch
        {
            RoundingMode.UP => true,
            RoundingMode.DOWN => false,
            RoundingMode.CEILING => !negative,
            RoundingMode.FLOOR => negative,
            RoundingMode.HALF_UP => half >= 0,
            RoundingMode.HALF_DOWN => half > 0,
            RoundingMode.HALF_EVEN => half > 0 || (half == 0 && !quotient.IsEven),
            RoundingMode.UNNECESSARY => throw new MathException("Scale insufficient to represent division"),
            _ => half > 0 || (half == 0 && !quotient.IsEven)
        };

        private static (BigInteger, int) Unscale(decimal value)
        {
            var bits = decimal.GetBits(value);
            var magnitude = (new BigInteger((uint)bits[2]) << 64) | (new BigInteger((uint)bits[1]) << 32) | (uint)bits[0];
            return (bits[3] < 0 ? -magnitude : magnitude, (bits[3] >> 16) & 0xFF);
        }

        private static decimal Compose(BigInteger unscaled, int scale)
        {
            var negative = unscaled.Sign < 0;
            var magnitude = BigInteger.Abs(unscaled);
            var limit = BigInteger.One << 96;
            while (scale > MaxScale || (magnitude >= limit && scale > 0))
            {
                var q = BigInteger.DivRem(magnitude, 10, out var r);
                magnitude = r >= 5 ? q + 1 : q;
                scale--;
            }

            if (magnitude >= limit) throw new MathException("Decimal value is out of range");
            var mask = new BigInteger(uint.MaxValue);
            return new decimal((int)(uint)(magnitude & mask), (int)(uint)((magnitude >> 32) & mask), (int)(uint)((magnitude >> 64) & mask), negative, (byte)scale);
        }

        // Apex Math.round and Math.roundToLong use HALF_EVEN.
        internal static double Round(double value) => double.IsNaN(value) ? 0 : global::System.Math.Round(value, MidpointRounding.ToEven);
        internal static long Round(decimal value) => Wide19CCompat.Round(value);
    }

    public static partial class Math
    {
        public static long roundToLong(double value) => (long)DecimalMath.Round(value);
        public static long roundToLong(decimal value) => DecimalMath.Round(value);
        public static long roundToLong(decimal? value) => DecimalMath.Round(value ?? throw new NullPointerException("Argument cannot be null."));
        public static long roundToLong(double? value) => roundToLong(value ?? throw new NullPointerException("Argument cannot be null."));
    }
}

namespace Apex.ApexSharp.Extensions
{
    public static class PlatformDecimalExtensions
    {
        public static decimal divide(this decimal value, decimal divisor, int scale, RoundingMode mode) => DecimalMath.Divide(value, divisor, Wide15ADecimal.CheckScale(scale), mode);
        public static decimal? divide(this decimal? value, decimal divisor, int scale, RoundingMode mode) => value == null ? null : DecimalMath.Divide(value.Value, divisor, Wide15ADecimal.CheckScale(scale), mode);
        public static long? round(this decimal? value, RoundingMode mode) => value == null ? null : Wide19CCompat.Round(value.Value, mode);
        public static decimal? pow(this decimal? value, int exponent) => value == null ? null : value.Value.pow(exponent);
        public static double? doubleValue(this decimal? value) => value == null ? null : (double)value.Value;
        public static int? precision(this decimal? value) => value == null ? null : value.Value.precision();
        public static string toPlainString(this decimal? value) => value?.toPlainString();
        public static string format(this decimal? value) => value?.format();
    }
}
