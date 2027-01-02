using System.Globalization;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using P = Apex.ApexSharp.Extensions.PrimitiveExtensions;

namespace Apex.System;

public sealed partial class ApexDecimal
{
    // System.Decimal has no negative scale, so the count of implied trailing zeros rides along here.
    internal int Shift;
    private object raw;

    internal object Boxed() => Shift == 0 ? v : raw ??= Wide15ADecimal.Tag(v, Shift);
}

// Negative-scale Decimal arithmetic with java.math.BigDecimal semantics.
public static partial class Wide15ADecimal
{
    private static readonly ConditionalWeakTable<object, StrongBox<int>> Tags = new();
    private static volatile bool any;
    private static readonly Regex Shape = new(@"^([+-]?)([0-9]*)(?:\.([0-9]*))?[eE]([+-]?[0-9]{1,9})\z", RegexOptions.Compiled);

    internal static object Tag(decimal v, int shift)
    {
        object o = v;
        if (shift > 0) { Tags.AddOrUpdate(o, new StrongBox<int>(shift)); any = true; }
        return o;
    }

    internal static int ShiftOf(object o) =>
        !any || o == null ? 0 : o is ApexDecimal d ? d.Shift : o is decimal && Tags.TryGetValue(o, out var s) ? s.Value : 0;

    internal static string TextOf(object o) => ShiftOf(o) is var s and > 0 ? Text((decimal)ApexBoxing.Unbox(o), s) : null;

    internal static ApexDecimal Make(decimal v, int shift)
    {
        if (shift <= 0) return new ApexDecimal(v);
        if (v.Scale != 0) v = decimal.Truncate(v) + 0m;
        var d = new ApexDecimal(v) { Shift = shift };
        any = true;
        return d;
    }

    internal static int CheckScale(int scale) => scale is < -33 or > 33 ? throw new MathException("Invalid scale: " + scale) : scale;

    private static (BigInteger U, int S) Parts(decimal v, int shift)
    {
        var bits = decimal.GetBits(v);
        var u = (new BigInteger((uint)bits[2]) << 64) | (new BigInteger((uint)bits[1]) << 32) | (uint)bits[0];
        if (bits[3] < 0) u = -u;
        var s = (bits[3] >> 16) & 0xFF;
        return shift > 0 ? (u / BigInteger.Pow(10, shift), -shift) : (u, s);
    }

    private static (BigInteger U, int S) Parts(ApexDecimal d) => Parts(ApexDecimal.V(d), d.Shift);

    private static ApexDecimal Build(BigInteger u, int s)
    {
        var shift = s < 0 ? -s : 0;
        if (shift > 0) { u *= BigInteger.Pow(10, shift); s = 0; }
        var limit = BigInteger.One << 96;
        var mag = BigInteger.Abs(u);
        while (s > 28 || mag >= limit && s > 0) { mag = (mag + 5) / 10; s--; }
        if (mag >= limit) throw new OverflowException("Value was either too large or too small for a Decimal.");
        var mask = new BigInteger(uint.MaxValue);
        var v = new decimal((int)(uint)(mag & mask), (int)(uint)((mag >> 32) & mask), (int)(uint)((mag >> 64) & mask), u.Sign < 0, (byte)s);
        return Make(v, shift);
    }

    internal static string Text(decimal v, int shift)
    {
        var (u, s) = Parts(v, shift);
        var digits = BigInteger.Abs(u).ToString(CultureInfo.InvariantCulture);
        var adj = digits.Length - 1 - s;
        return (u.Sign < 0 ? "-" : "") + digits[0] + (digits.Length > 1 ? "." + digits[1..] : "") + "E+" + adj;
    }

    internal static int ShiftIn(string text)
    {
        if (text == null || text.IndexOfAny(Exponents) < 0) return 0;
        var m = Shape.Match(text);
        if (!m.Success || m.Groups[2].Length + m.Groups[3].Length == 0) return 0;
        var s = m.Groups[3].Length - int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
        return s < 0 ? -s : 0;
    }
    private static readonly char[] Exponents = { 'e', 'E' };

    public static ApexDecimal Parse(object value)
    {
        var v = ApexParse.Decimal(value);
        var shift = ShiftIn(value as string);
        return shift > 0 ? Make(v, shift) : new ApexDecimal(v);
    }

    internal static object JsonNumber(JsonElement e)
    {
        var v = e.GetDecimal();
        var raw = e.GetRawText();
        return raw.IndexOfAny(Exponents) > 0 ? Tag(v, ShiftIn(raw)) : v;
    }

    internal static object Carry(object source, object result) =>
        result is decimal r && (source is string t ? ShiftIn(t) : ShiftOf(source)) is var s and > 0 ? Tag(r, s) : result;

    public static object Box(ApexDecimal d) => d?.Boxed();

    public static int Scale(ApexDecimal d) => -ApexDecimalShift(d) is var s and < 0 ? s : P.scale(d.v);
    private static int ApexDecimalShift(ApexDecimal d) { ApexDecimal.V(d); return d.Shift; }
    public static int Precision(ApexDecimal d) => d?.Shift > 0 ? BigInteger.Abs(Parts(d).U).ToString(CultureInfo.InvariantCulture).Length : P.precision(ApexDecimal.V(d));

    public static ApexDecimal Neg(ApexDecimal d) => Make(-ApexDecimal.V(d), d.Shift);
    public static ApexDecimal Abs(ApexDecimal d) => Make(global::System.Math.Abs(Wide19CCompat.A(d)), d.Shift);
    public static ApexDecimal Max(ApexDecimal a, ApexDecimal b) => Wide19CCompat.A(a) >= Wide19CCompat.A(b) ? a : b;
    public static ApexDecimal Min(ApexDecimal a, ApexDecimal b) => Wide19CCompat.A(a) <= Wide19CCompat.A(b) ? a : b;

    public static ApexDecimal SetScale(ApexDecimal d, int scale) => SetScale(d, scale, RoundingMode.HALF_EVEN);
    public static ApexDecimal SetScale(ApexDecimal d, int scale, RoundingMode mode) => Make(P.setScale(ApexDecimal.V(d), scale, mode), -scale);
    public static ApexDecimal SetScale(ApexDecimal d, int scale, RoundingMode? mode) => SetScale(d, scale, Wide19CCompat.A(mode));
    public static ApexDecimal Divide(ApexDecimal d, decimal by, int scale) => Divide(d, by, scale, RoundingMode.HALF_EVEN);
    public static ApexDecimal Divide(ApexDecimal d, decimal by, int scale, RoundingMode mode) => Make(DecimalMath.Divide(ApexDecimal.V(d), by, CheckScale(scale), mode), -scale);
    public static ApexDecimal Divide(ApexDecimal d, decimal by, int scale, RoundingMode? mode) => Divide(d, by, scale, Wide19CCompat.A(mode));

    public static ApexDecimal Strip(ApexDecimal d)
    {
        var (u, s) = Parts(d);
        if (u.IsZero) return new ApexDecimal(0m);
        while (true)
        {
            var q = BigInteger.DivRem(u, 10, out var r);
            if (!r.IsZero) break;
            u = q; s--;
        }
        return Build(u, s);
    }

    public static ApexDecimal Pow(ApexDecimal d, int n)
    {
        var r = P.pow(ApexDecimal.V(d), n);
        return d.Shift > 0 && n > 0 ? Make(r, d.Shift * n) : new ApexDecimal(r);
    }

    private static bool Plain(ApexDecimal a, ApexDecimal b) { ApexDecimal.V(a); ApexDecimal.V(b); return a.Shift == 0 && b.Shift == 0; }

    private static ApexDecimal Sum(ApexDecimal a, ApexDecimal b, int sign)
    {
        var (x, xs) = Parts(a);
        var (y, ys) = Parts(b);
        var s = global::System.Math.Max(xs, ys);
        x *= BigInteger.Pow(10, s - xs);
        y *= BigInteger.Pow(10, s - ys);
        return Build(x + sign * y, s);
    }

    public static ApexDecimal Add(ApexDecimal a, ApexDecimal b) => Plain(a, b) ? new ApexDecimal(a.v + b.v) : Sum(a, b, 1);
    public static ApexDecimal Sub(ApexDecimal a, ApexDecimal b) => Plain(a, b) ? new ApexDecimal(a.v - b.v) : Sum(a, b, -1);
    public static ApexDecimal Mul(ApexDecimal a, ApexDecimal b)
    {
        if (Plain(a, b)) return new ApexDecimal(a.v * b.v);
        var (x, xs) = Parts(a);
        var (y, ys) = Parts(b);
        return Build(x * y, xs + ys);
    }

    public static ApexDecimal Div(ApexDecimal a, ApexDecimal b)
    {
        if (Plain(a, b)) return new ApexDecimal(a.v / b.v);
        var fallback = a.v / b.v;
        var (x, xs) = Parts(a);
        var (y, ys) = Parts(b);
        var pref = xs - ys;
        if (x.IsZero) return Build(0, pref);
        // Find the exact quotient at the smallest scale at or above the preferred one.
        for (var s = pref; s <= 28; s++)
        {
            var k = s - pref;
            var q = BigInteger.DivRem(x * BigInteger.Pow(10, k), y, out var r);
            if (r.IsZero) return Build(q, s);
        }
        return new ApexDecimal(fallback);
    }
}

// A decimal written the way BigDecimal.toString writes it.
[JsonConverter(typeof(Wide15ANumber.Writer))]
internal sealed class Wide15ANumber
{
    private readonly string text;
    private Wide15ANumber(string t) { text = t; }
    public override string ToString() => text;
    internal static Wide15ANumber Raw(string t) => new(t);

    internal static object Of(object value)
    {
        var raw = value is ApexDecimal a ? a.Boxed() : value;
        if (raw is not decimal d) return raw;
        var s = Wide15ADecimal.ShiftOf(raw);
        if (s > 0) return new Wide15ANumber(Wide15ADecimal.Text(d, s));
        return d.Scale > 6 && global::System.Math.Abs(d) < 0.000001m ? new Wide15ANumber(DoubleDecimal.Text(d)) : raw;
    }

    internal sealed class Writer : JsonConverter<Wide15ANumber>
    {
        public override Wide15ANumber Read(ref Utf8JsonReader reader, global::System.Type type, JsonSerializerOptions options) => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, Wide15ANumber value, JsonSerializerOptions options) => writer.WriteRawValue(value.text, true);
    }
}
