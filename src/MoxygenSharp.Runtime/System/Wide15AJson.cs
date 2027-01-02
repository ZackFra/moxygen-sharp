using System.Globalization;
using ClrType = global::System.Type;
using Rx = global::System.Text.RegularExpressions.Regex;

namespace Apex.System;

public sealed partial class ID
{
    private ID() { value = ""; }
    // JSON deserialization is the one place an empty Id comes from.
    internal static void CheckCompared(object a, object b)
    {
        if (a is ID { value.Length: 0 } && b is "" || b is ID { value.Length: 0 } && a is "") throw new StringException("Invalid id: ");
    }
    internal static ID FromJson(string text) => text.Length == 0 ? new ID() : valueOf(text);
}

public static partial class JSON
{
    [ThreadStatic] private static bool keepExponents;

    private static object ReadUntyped(string json)
    {
        var outer = keepExponents;
        keepExponents = json != null && json.IndexOfAny(new[] { 'e', 'E' }) >= 0;
        try { return deserializeUntyped(json); }
        finally { keepExponents = outer; }
    }

    private static object ReadTyped(string json, Type apexType, bool strict)
    {
        var outer = keepExponents;
        keepExponents = json != null && json.IndexOfAny(new[] { 'e', 'E' }) >= 0;
        try { return Deserialize(json, apexType, strict); }
        catch (JSONException e) when (e.InnerException is FormatException && apexType?.clr() is { } w && (ApexBoxing.Underlying(w) ?? Nullable.GetUnderlyingType(w) ?? w) == typeof(long) &&
            Rx.Match(json, @"^\s*(-?[0-9.eE+-]+)\s*\z") is { Success: true } big)
        {
            throw new JSONException($"Numeric value ({big.Groups[1].Value}) out of range of long (-9223372036854775808 - 9223372036854775807) at [line:1, column:{2 * json.TrimEnd().Length + 1}]", e);
        }
        catch (JSONException e) when (e.InnerException is global::System.Text.Json.JsonException && apexType?.clr() is { } t && Wide15AJsonEnd.Scan(json) is { } cut)
        {
            EarlyFailure(json, cut, apexType, t, strict);
            throw;
        }
        finally { keepExponents = outer; }
    }

    // The org converts while it parses, so a bad value ahead of the cut is reported first.
    private static void EarlyFailure(string json, Wide15AJsonEnd cut, Type apexType, ClrType t, bool strict)
    {
        var first = json.TrimStart()[0];
        var g = t.IsGenericType ? t.GetGenericTypeDefinition() : null;
        if (UserClass(t) && first != '{' && first != 'n') throw new JSONException("Malformed JSON: Expected '{' at the beginning of object");
        if (g == typeof(Map<,>) && first != '{' && first != 'n') throw new JSONException("Malformed JSON: Expected '{' at the beginning of Map");
        if (cut.Repaired == null || !(UserClass(t) || g == typeof(Map<,>) || g == typeof(List<>) || g == typeof(Set<>))) return;
        var outer = reading;
        reading = new Reading { Text = cut.Repaired };
        try { Deserialize(cut.Repaired, apexType, strict); }
        catch (JSONException) { throw; }
        catch (global::System.Exception) { }
        finally { reading = outer; }
    }

    private static bool Primitive(ClrType t) => t == typeof(string) || t == typeof(int) || t == typeof(long) || t == typeof(decimal) || t == typeof(double) || t == typeof(bool) ||
        t == typeof(Date) || t == typeof(Datetime) || t == typeof(Time) || t == typeof(ID) || t == typeof(Blob);

    private static readonly Rx RealText15 = new(@"^[+-]?(?:[0-9]+\.?[0-9]*|\.[0-9]+)(?:[eE][+-]?[0-9]+)?\z");
    private static readonly Rx NumberText15 = new(@"\G-?[0-9]+(?:\.[0-9]+)?(?:[eE][+-]?[0-9]+)?");
    private static readonly Rx Hour = new(@"^[Tt]([0-9]{2})(?::([0-9]{2}))?(?::([0-9]{2}))?");

    private static bool ReadRoot(object untyped, ClrType target, bool strict, out object result)
    {
        result = null;
        if (reading == null || untyped == null || target == null || target == typeof(object)) return false;
        var wrapped = ApexBoxing.Underlying(target);
        var t = wrapped ?? Nullable.GetUnderlyingType(target) ?? target;
        object Out(object v) => v != null && wrapped != null ? ApexBoxing.Wrap(v, target) : v;

        if (t.IsGenericType)
        {
            var g = t.GetGenericTypeDefinition();
            if (g != typeof(List<>) && g != typeof(Set<>) && g != typeof(Map<,>)) return false;
            if (g != typeof(Map<,>) && untyped is not global::System.Collections.IList) throw new JSONException("Malformed JSON: Expected '[' at the beginning of List/Set");
            reading.Inside++;
            try { result = ConvertValue(untyped, target, strict); }
            finally { reading.Inside--; }
            return true;
        }
        if (!Primitive(t)) return false;

        var pos = 0;
        Src node;
        try { node = Scan(reading.Text, ref pos, null, 0); }
        catch (global::System.Exception) { return false; }
        var nested = untyped is Map<string, object> or global::System.Collections.IList;
        var text = untyped switch
        {
            string s => s,
            bool b => b ? "true" : "false",
            _ when nested => reading.Text[node.Start].ToString(),
            _ => NumberText15.Match(reading.Text, node.Start) is { Success: true } num0 ? num0.Value : reading.Text.Substring(node.Start, node.End - node.Start),
        };
        var at = " at" + Where(node.Start);
        JSONException Mismatch() => new("Value does not match expected type" + at);
        var quoted = untyped is string;
        var inv = CultureInfo.InvariantCulture;

        if (t == typeof(string)) { result = text; return true; }
        if (t == typeof(int) || t == typeof(long) || t == typeof(decimal) || t == typeof(double) || t == typeof(bool))
        {
            if (nested || untyped is bool && t != typeof(bool)) throw new JSONException("Can not deserialize: unexpected array" + at);
            var v = text.Trim();
            if (quoted && v.Length == 0) return true;
            if (t == typeof(bool))
            {
                if (untyped is bool) result = Out(untyped);
                else if (quoted) result = v == "true" ? Out(true) : v == "false" ? Out(false) : throw Mismatch();
                else if (untyped is int n) result = Out(n != 0);
                else return false;
                return true;
            }
            if (t == typeof(int) || t == typeof(long))
            {
                if (quoted)
                {
                    if (!Digits.IsMatch(v)) throw Mismatch();
                    if (t == typeof(int)) result = int.TryParse(v, NumberStyles.AllowLeadingSign, inv, out var i) ? Out(i) : throw Mismatch();
                    else result = long.TryParse(v, NumberStyles.AllowLeadingSign, inv, out var l) ? Out(l) : throw Mismatch();
                    return true;
                }
                var d = decimal.Truncate(Convert.ToDecimal(untyped, inv));
                var far = $" at [line:1, column:{2 * node.End + 1}]";
                if (t == typeof(int))
                {
                    if (d < int.MinValue || d > int.MaxValue)
                        throw new JSONException($"Numeric value ({text}) out of range of int" + (untyped is long ? "" : " (-2147483648 - 2147483647)") + far);
                    result = Out((int)d);
                }
                else
                {
                    if (d < long.MinValue || d > long.MaxValue)
                        throw new JSONException($"Numeric value ({text}) out of range of long (-9223372036854775808 - 9223372036854775807)" + far);
                    result = Out((long)d);
                }
                return true;
            }
            if (quoted && !RealText15.IsMatch(v) && !(t == typeof(double) && v is "NaN" or "Infinity" or "-Infinity")) throw Mismatch();
            object num;
            try { num = ConvertValue(quoted ? v : untyped, t, strict); }
            catch (JSONException) when (quoted) { throw Mismatch(); }
            result = Out(t == typeof(decimal) ? Wide15ADecimal.Carry(quoted ? v : untyped, num) : num);
            return true;
        }
        if (t == typeof(ID))
        {
            if (nested) throw new JSONException("bad id" + Where(node.Start + 1));
            try { result = IdOf(text); }
            catch (StringException e)
            {
                throw new JSONException("bad id " + text.Trim() + (quoted ? After(node) : $" at [line:1, column:{2 * node.End + 1}]"), e);
            }
            return true;
        }
        if (t == typeof(Blob)) { result = Decode(text); return true; }

        // Dates and times report errors without a position at the top level.
        if (untyped is true && (t == typeof(Datetime) || t == typeof(Time))) throw new JSONException("Invalid format: \"true\" is malformed at \"rue\"");
        reading.At = node;
        try { result = Checked(text, node, t, strict, () => ConvertValue(untyped, t, strict)); }
        catch (JSONException e)
        {
            var msg = Rx.Replace(e.Message, @"( at)? \[line:\d+, column:\d+\]$", "");
            if (msg.EndsWith("monthOfYear must be in the range")) msg += " [1,12]";
            else if (msg.EndsWith("hourOfDay must be in the range")) msg += " [0,23]";
            else if (msg.EndsWith("minuteOfHour must be in the range") || msg.EndsWith("secondOfMinute must be in the range")) msg += " [0,59]";
            else if (msg.EndsWith("dayOfMonth must be in the range"))
            {
                var p = IsoDay.Match(text).Value.Split('-');
                msg += $" [1,{DateTime.DaysInMonth(int.Parse(p[0], inv), int.Parse(p[1], inv))}]";
            }
            throw new JSONException(msg, e);
        }
        finally { reading.At = null; }
        return true;
    }

    private static int KeyAt(object map, string key)
    {
        var n = NodeOf(map);
        if (n?.Members == null || !n.Members.TryGetValue(key, out var c)) return 0;
        var k = n.Order.IndexOf(c);
        return k > 0 ? n.Order[k - 1].End : c.Key;
    }

    private static ID IdOf(string text) => text.Length > 0 && text.Trim().Length != text.Length ? throw new StringException("Invalid id: " + text) : ID.FromJson(text);

    private static void CheckClock(string text, string rest)
    {
        var m = Hour.Match(rest);
        if (!m.Success) return;
        string[] names = { "hourOfDay", "minuteOfHour", "secondOfMinute" };
        for (var g = 1; g <= 3; g++)
        {
            if (!m.Groups[g].Success) break;
            var v = int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture);
            if (v > (g == 1 ? 23 : 59) && !(g == 1 && v == 24))
                throw new JSONException($"Cannot parse \"{text}\": Value {v} for {names[g - 1]} must be in the range" + Where((reading.At?.Start ?? 0) + 1));
        }
    }
}
