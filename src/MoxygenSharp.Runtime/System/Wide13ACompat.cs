using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using AccessLevel = Apex.System.System.AccessLevel;
using ClrType = global::System.Type;
using G = global::System.Collections.Generic;
using Rx = global::System.Text.RegularExpressions.Regex;
using RxO = global::System.Text.RegularExpressions.RegexOptions;

namespace Apex.System;

public static class Wide13ACompat
{
    // ---------- construction ----------

    public static void Early(int count) { }

    private static readonly ConcurrentDictionary<ClrType, MethodInfo> PreInits = new();

    // Initializers of subclasses with explicit constructors run outermost first, before the base class.
    public static void PreInit(object instance, ClrType root)
    {
        for (var t = instance.GetType(); t != null && t != root && t != typeof(object); t = t.BaseType)
        {
            var m = PreInits.GetOrAdd(t, x => x.GetMethod("moxygenPreInit", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, ClrType.EmptyTypes, null));
            if (m == null) continue;
            try { m.Invoke(instance, null); }
            catch (TargetInvocationException e) when (e.InnerException != null) { ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
        }
    }

    internal static int ListSize(int size) => size >= 0 ? size : throw new ListException("Invalid initial list size: " + size);

    // ---------- security ----------

    private static readonly G.HashSet<string> BareUnsupported = new(StringComparer.OrdinalIgnoreCase)
    {
        "Profile", "Organization", "ApexClass", "ApexTrigger", "UserLicense", "Report", "FlowDefinitionView", "OrgWideEmailAddress", "LoginGeo", "ApexPage", "ApexComponent",
    };

    // A count that runs in user mode by default fails like an inline one.
    internal static string DefaultCount(string soql) { SecurityEnforcement.Prepare(soql, AccessLevel.SYSTEM_MODE, true); return soql; }

    internal static string Suffix(string name) => BareUnsupported.Contains(name) ? "" : Wide10ACompat.UnsupportedSuffix;
}

internal static partial class StandardRecordDefaults
{
    private static readonly string[] UserRequired =
        { "Username", "LastName", "Email", "Alias", "TimeZoneSidKey", "LocaleSidKey", "EmailEncodingKey", "ProfileId", "LanguageLocaleKey" };

    private static Database.Error MissingUserFields(SObject r)
    {
        G.List<string> missing = null;
        foreach (var f in UserRequired)
        {
            var v = r.GetStoredField(f);
            if (v != null && !(v is string s && string.IsNullOrWhiteSpace(s))) continue;
            if (f == "ProfileId" && r.GetParents().Any(p => string.Equals(p.Key, "Profile", StringComparison.OrdinalIgnoreCase) && p.Value != null)) continue;
            (missing ??= new()).Add(f);
        }
        if (missing == null) return null;
        var e = Err(StatusCode.REQUIRED_FIELD_MISSING, "Required fields are missing: [" + string.Join(", ", missing) + "]");
        foreach (var f in missing) e.AddField(f);
        return e;
    }
}

// A JSON object that repeats a key, as Apex writes for shadowed fields.
[JsonConverter(typeof(Wide13APairs.Writer))]
internal sealed class Wide13APairs : G.List<KeyValuePair<string, object>>
{
    internal sealed class Writer : JsonConverter<Wide13APairs>
    {
        public override Wide13APairs Read(ref Utf8JsonReader reader, ClrType type, JsonSerializerOptions options) => throw new NotSupportedException();
        public override void Write(Utf8JsonWriter writer, Wide13APairs value, JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            foreach (var (k, v) in value)
            {
                writer.WritePropertyName(k);
                JsonSerializer.Serialize(writer, v, options);
            }
            writer.WriteEndObject();
        }
    }
}

public static partial class JSON
{
    // ---------- serialization ----------

    private static void CheckWritable(object value)
    {
        switch (value)
        {
            case Type: throw new JSONException("Type unsupported in JSON: common.apex.runtime.bytecode.BytecodeApexObjectType");
            case Pattern: throw new JSONException("Type unsupported in JSON: java.util.regex.Pattern");
            case Matcher: throw new JSONException("Type unsupported in JSON: java.util.regex.Matcher");
            case DmlException d when d.GetType() == typeof(DmlException) && !d.FromUser:
                throw new JSONException("Type unsupported in JSON: DmlException");
            case Exception e when e.GetType().Assembly == typeof(JSON).Assembly:
                throw new JSONException("Apex Type unsupported in JSON: " + ApexExceptions.TypeName(e.GetType()));
        }
    }

    private static JSONException CycleIn(object value)
    {
        if (!apexOrder || value.GetType().Assembly == typeof(JSON).Assembly) return Cycle();
        try { return new JSONException("Cycle detected. Multiple references to " + ApexText.Format(value)); }
        catch (global::System.Exception) { return Cycle(); }
    }

    [ThreadStatic] private static bool keepShadowed;

    private static string WriteUser(object value, bool suppress)
    {
        var outer = keepShadowed;
        keepShadowed = true;
        try { return Unescaped(JsonSerializer.Serialize(ToPlain(value, suppress), DoubleFormat.Options)); }
        finally { keepShadowed = outer; }
    }

    private static object WithShadows(G.Dictionary<string, object> dict, G.List<G.List<string>> levels, G.Dictionary<int, G.Dictionary<string, object>> shadows)
    {
        var pairs = new Wide13APairs();
        for (var i = 0; i < levels.Count; i++)
            foreach (var k in levels[i])
                pairs.Add(new(k, shadows.TryGetValue(levels.Count - 1 - i, out var s) && s.TryGetValue(k, out var v) ? v : dict[k]));
        return pairs;
    }

    // ---------- deserialization ----------

    private sealed class Src
    {
        public int Start, End, Key = -1;
        public G.Dictionary<string, Src> Members;
        public G.List<Src> Items;
        public G.List<Src> Order;
    }

    private sealed class Reading
    {
        public string Text;
        public object Root;
        public G.Dictionary<object, Src> Nodes;
        public Src At;
        public int Inside;
    }

    [ThreadStatic] private static Reading reading;

    private static object ReadUser(string json, Type apexType, bool strict)
    {
        var outer = reading;
        reading = new Reading { Text = json };
        try { return ReadTyped(json, apexType, strict); }
        finally { reading = outer; }
    }

    private static bool UserClass(ClrType t) => t != null && t.IsClass && ExceptionOrigin.IsUser(t.Assembly) && t.Namespace != "Moxygen" && !typeof(SObject).IsAssignableFrom(t);

    private static void BeginRead(object untyped, ClrType target)
    {
        if (reading == null) return;
        reading.Root = untyped;
        CheckRecord(untyped, target, null);
        if (untyped != null && untyped is not Map<string, object> && UserClass(target))
            throw new JSONException("Malformed JSON: Expected '{' at the beginning of object");
    }

    private static bool SkipMember(object owner, string key, bool strict, BindingFlags flags)
    {
        if (reading == null || !UserClass(owner.GetType())) return false;
        if (key.Length == 0)
        {
            if (strict) throw new JSONException("Unknown field: " + ApexTypeName(owner.GetType()) + ".");
            return true;
        }
        for (var t = owner.GetType(); t != null && t != typeof(object); t = t.BaseType)
            foreach (var m in t.GetMembers(flags))
            {
                if (m is not (FieldInfo or PropertyInfo) || !string.Equals(JsonName(m.Name), key, StringComparison.OrdinalIgnoreCase)) continue;
                if (!IsTransient(m)) return false;
                if (strict) throw new JSONException("Field is not deserializable: " + ApexTypeName(t) + "." + JsonName(m.Name));
                return true;
            }
        return false;
    }

    private static Src NodeOf(object container)
    {
        if (reading.Nodes == null)
        {
            reading.Nodes = new(ReferenceEqualityComparer.Instance);
            var pos = 0;
            try { Scan(reading.Text, ref pos, reading.Root, 0); }
            catch (global::System.Exception) { }
        }
        return container != null && reading.Nodes.TryGetValue(container, out var n) ? n : null;
    }

    private static void Ws(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }

    private static string Quoted(string s, ref int i)
    {
        var from = i++;
        var escaped = false;
        while (s[i] != '"') { if (s[i] == '\\') { escaped = true; i++; } i++; }
        i++;
        if (!escaped) return s.Substring(from + 1, i - from - 2);
        using var d = JsonDocument.Parse(s.Substring(from, i - from));
        return d.RootElement.GetString();
    }

    private static Src Scan(string s, ref int i, object value, int depth)
    {
        if (depth > 200) throw new InvalidOperationException();
        Ws(s, ref i);
        var n = new Src { Start = i };
        if (s[i] == '{')
        {
            n.Members = new();
            n.Order = new();
            var map = value as Map<string, object>;
            if (map != null) reading.Nodes[map] = n;
            i++; Ws(s, ref i);
            while (s[i] != '}')
            {
                var keyAt = i;
                var key = Quoted(s, ref i);
                Ws(s, ref i); i++;
                var child = Scan(s, ref i, map?.get(key), depth + 1);
                child.Key = keyAt;
                n.Members[key] = child;
                n.Order.Add(child);
                Ws(s, ref i);
                if (s[i] == ',') { i++; Ws(s, ref i); }
            }
            i++;
        }
        else if (s[i] == '[')
        {
            n.Items = new();
            var list = value as global::System.Collections.IList;
            if (list != null) reading.Nodes[list] = n;
            i++; Ws(s, ref i);
            while (s[i] != ']')
            {
                var k = n.Items.Count;
                n.Items.Add(Scan(s, ref i, list != null && k < list.Count ? list[k] : null, depth + 1));
                Ws(s, ref i);
                if (s[i] == ',') { i++; Ws(s, ref i); }
            }
            i++;
        }
        else if (s[i] == '"') Quoted(s, ref i);
        else while (i < s.Length && s[i] is not (',' or '}' or ']') && !char.IsWhiteSpace(s[i])) i++;
        n.End = i;
        return n;
    }

    private static string Where(int pos)
    {
        int line = 1, col = 1;
        var s = reading.Text;
        for (var k = 0; k < pos && k < s.Length; k++) { if (s[k] == '\n') { line++; col = 1; } else col++; }
        return $" [line:{line}, column:{col}]";
    }

    // The org reports most conversion errors one character into the enclosing object or array.
    private static string Here() => " at" + Where((reading.At?.Start ?? 0) + 1);
    private static string After(Src n) => " at" + Where(n?.End ?? 0);

    private static object Field(Map<string, object> fields, string key, ClrType target, object owner, bool strict)
    {
        var value = fields.get(key);
        CheckRecord(value, target, key);
        if (reading == null || value == null || !UserClass(owner.GetType())) return Member(value, target, owner, strict);
        var outer = reading.At;
        reading.At = NodeOf(fields);
        reading.Inside++;
        try
        {
            var node = reading.At?.Members != null && reading.At.Members.TryGetValue(key, out var c) ? c : null;
            return Checked(value, node, target, strict, () => Member(value, target, owner, strict));
        }
        finally { reading.Inside--; reading.At = outer; }
    }

    private static object Item(object list, int index, object value, ClrType target, bool strict)
    {
        if (value == null) CheckNullElement(list, index, null, target);
        CheckRecord(value, target, null);
        if (reading == null || reading.Inside == 0 || value == null) return Element(value, target, strict);
        var outer = reading.At;
        reading.At = NodeOf(list);
        try
        {
            var node = reading.At?.Items != null && index < reading.At.Items.Count ? reading.At.Items[index] : null;
            if (node != null && index > 0) reading.At = new Src { Start = reading.At.Items[index - 1].End - 1 };
            return Checked(value, node, target, strict, () => Element(value, target, strict));
        }
        finally { reading.At = outer; }
    }

    private static object Entry(object map, string key, object value, ClrType target, bool strict)
    {
        if (value == null) CheckNullElement(map, 0, key ?? "", target);
        CheckRecord(value, target, key);
        if (reading == null || reading.Inside == 0 || value == null) return Element(value, target, strict);
        var outer = reading.At;
        reading.At = NodeOf(map);
        try
        {
            var node = reading.At?.Members != null && reading.At.Members.TryGetValue(key, out var c) ? c : null;
            if (node != null && reading.At.Order.IndexOf(node) is var k and > 0) reading.At = new Src { Start = reading.At.Order[k - 1].End - 1 };
            return Checked(value, node, target, strict, () => Element(value, target, strict));
        }
        finally { reading.At = outer; }
    }

    private static object EntryKey(object map, string key, ClrType target, bool strict)
    {
        if (reading == null || reading.Inside == 0) return KeyElement(key, target, strict);
        if (key.Length == 0 && target == typeof(ID)) return ID.FromJson(key);
        try { return KeyElement(key, target, strict); }
        catch (JSONException e) when (e.Message.Contains(" does not have an enum value ") && !e.Message.EndsWith("]"))
        {
            throw new JSONException(e.Message + " at" + Where(NodeOf(map)?.Members is { } m && m.TryGetValue(key, out var c) ? c.Key : 0), e);
        }
        catch (JSONException e) when (e.Message.EndsWith(OldPlace, StringComparison.Ordinal))
        {
            var at = KeyAt(map, key);
            throw new JSONException(e.Message[..^OldPlace.Length] + " at" + Where(at), e);
        }
    }

    private const string OldPlace = " at [line:1, column:1]";
    private static readonly Rx Digits = new(@"^[+-]?[0-9]+\z", RxO.Compiled);
    private static readonly Rx IsoDay = new(@"^[0-9]{1,9}(?:-[0-9]{1,2}){0,2}", RxO.Compiled);
    private static readonly Rx IsoTime = new(@"^([0-9]{1,2})(?::([0-9]{1,2})(?::([0-9]{1,2})(?:[.,]([0-9]+))?)?)?(Z|z|[+-][0-9]{2}(?::?[0-9]{2})?)?\z", RxO.Compiled);

    private static JSONException BadInput(string text) => new("For input string: \"" + text + "\"" + Here());
    private static JSONException BadFormat(string text, string rest = null) =>
        new("Invalid format: \"" + text + "\"" + (rest == null ? "" : " is malformed at \"" + rest + "\"") + Here());

    private static string Found(object value) => value switch
    {
        string s => "\"" + s + "\" at" + Where((reading.At?.Start ?? 0) + 1),
        Map<string, object> => "{" + Here(),
        global::System.Collections.IList => Where((reading.At?.Start ?? 0) + 1).TrimStart(),
        _ => "null" + Here(),
    };

    private static object Checked(object value, Src node, ClrType target, bool strict, Func<object> convert)
    {
        var wrapped = ApexBoxing.Underlying(target);
        var t = wrapped ?? Nullable.GetUnderlyingType(target) ?? target;
        object Out(object v) => wrapped != null ? ApexBoxing.Wrap(v, target) : v;

        if (t == typeof(object)) return convert();
        var nested = value is Map<string, object> or global::System.Collections.IList;
        var primitive = t == typeof(string) || t == typeof(int) || t == typeof(long) || t == typeof(decimal) || t == typeof(double) || t == typeof(bool) ||
            t == typeof(Date) || t == typeof(Datetime) || t == typeof(Time) || t == typeof(ID) || t == typeof(Blob);
        if (t.IsEnum && t.Assembly != typeof(JSON).Assembly && !nested)
        {
            var name = value is bool flag ? (flag ? "true" : "false") : Convert.ToString(value, CultureInfo.InvariantCulture);
            if (value is not string || !Enum.TryParse(t, name, true, out _))
                throw new JSONException("The type " + ApexExceptions.TypeName(t) + " does not have an enum value " + name + Here());
            return convert();
        }
        if (!primitive)
        {
            if (t.IsGenericType)
            {
                var g = t.GetGenericTypeDefinition();
                if ((g == typeof(List<>) || g == typeof(Set<>)) && value is not global::System.Collections.IList ||
                    g == typeof(Map<,>) && value is not Map<string, object>)
                    throw new JSONException("Expected " + ApexCovariance.Name(t) + " but found " + Found(value));
                if (g == typeof(Iterable<>)) throw new JSONException("Expected System.Iterable but found " + Found(value));
            }
            if (t == typeof(Type)) throw new JSONException("Expected System.Type but found " + Found(value));
            if (!nested || value is global::System.Collections.IList) { if (UserClass(t)) throw new JSONException("Expected " + ApexTypeName(t) + " but found " + Found(value)); }
            return convert();
        }

        if (nested) throw new JSONException("Illegal value for primitive");
        var text = value switch
        {
            string s => s,
            bool b => b ? "true" : "false",
            _ when node != null => reading.Text.Substring(node.Start, node.End - node.Start),
            _ => Convert.ToString(value, CultureInfo.InvariantCulture),
        };

        if (t == typeof(string)) return text;
        if (t == typeof(bool)) return value is bool ? convert() : throw new JSONException("Illegal value for boolean: " + text + After(node));
        if (t == typeof(int))
        {
            if (value is int) return convert();
            return Digits.IsMatch(text) && int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var i) ? Out(i) : throw BadInput(text);
        }
        if (t == typeof(long))
        {
            if (value is int or long) return convert();
            return Digits.IsMatch(text) && long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var l) ? Out(l) : throw BadInput(text);
        }
        if (t == typeof(decimal) || t == typeof(double))
        {
            if (t == typeof(decimal) && text.Any(char.IsWhiteSpace))
                throw new JSONException("Character " + text.First(char.IsWhiteSpace) + " is neither a decimal digit number, decimal point, nor \"e\" notation exponential mark." + Here());
            if (t == typeof(double) && text.Length == 0) throw new JSONException("empty String" + Here());
            try
            {
                if (t == typeof(decimal) && Wide15ADecimal.ShiftIn(text) > 0) return Out(Wide15ADecimal.Carry(text, ConvertValue(value, t, strict)));
                return value is bool ? Out(Wide10CCompat.JsonScalar(text, t)) : convert();
            }
            catch (JSONException e) when (e.Message.EndsWith(OldPlace, StringComparison.Ordinal))
            { throw new JSONException(e.Message[..^OldPlace.Length] + Here(), e); }
        }
        if (t == typeof(ID))
        {
            try { return IdOf(text); }
            catch (StringException e) { throw new JSONException("bad id " + text + After(node), e); }
        }
        if (t == typeof(Blob)) return Decode(text);
        if (t == typeof(Time)) return ReadTime(text);

        var day = IsoDay.Match(text);
        if (!day.Success) throw BadFormat(text);
        var rest = text[day.Length..];
        if (rest.Length > 0 && (t == typeof(Date) || rest[0] is not ('T' or 't'))) throw BadFormat(text, rest);
        var parts = day.Value.Split('-');
        var year = int.Parse(parts[0], CultureInfo.InvariantCulture);
        var month = parts.Length > 1 ? int.Parse(parts[1], CultureInfo.InvariantCulture) : 1;
        var dom = parts.Length > 2 ? int.Parse(parts[2], CultureInfo.InvariantCulture) : 1;
        if (month is < 1 or > 12) throw new JSONException($"Cannot parse \"{text}\": Value {month} for monthOfYear must be in the range" + Where((reading.At?.Start ?? 0) + 1));
        if (year is >= 1 and <= 9999 && (dom < 1 || dom > DateTime.DaysInMonth(year, month)))
            throw new JSONException($"Cannot parse \"{text}\": Value {dom} for dayOfMonth must be in the range" + Where((reading.At?.Start ?? 0) + 1));
        if (t == typeof(Date)) return year >= 1 && dom >= 1 && dom <= DateTime.DaysInMonth(year is >= 1 and <= 9999 ? year : 2000, month) ? Date.newInstance(year, month, dom) : convert();
        if (rest.Length == 0 && year is >= 1 and <= 9999) return Datetime.newInstanceGmt(year, month, dom, 0, 0, 0);
        CheckClock(text, rest);
        try { return convert(); }
        catch (JSONException e) { throw new JSONException($"Cannot parse \"{text}\"" + Here(), e); }
    }

    private static Time ReadTime(string text)
    {
        var m = IsoTime.Match(text);
        if (!m.Success)
        {
            var lead = Rx.Match(text, @"^[0-9]{1,2}(?::[0-9]{1,2}(?::[0-9]{1,2}(?:[.,][0-9]+)?)?)?");
            throw BadFormat(text, lead.Length > 0 ? text[lead.Length..] : null);
        }
        int Part(int g) => m.Groups[g].Success ? int.Parse(m.Groups[g].Value, CultureInfo.InvariantCulture) : 0;
        CheckClock(text, m);
        var ms = m.Groups[4].Success ? int.Parse(m.Groups[4].Value.PadRight(3, '0')[..3], CultureInfo.InvariantCulture) : 0;
        var time = Time.newInstance(Part(1), Part(2), Part(3), ms);
        var zone = m.Groups[5].Value;
        if (zone is "Z" or "z") return time;
        if (zone.Length > 0)
        {
            var z = zone[1..].Replace(":", "");
            var offset = int.Parse(z[..2], CultureInfo.InvariantCulture) * 60 + (z.Length > 2 ? int.Parse(z[2..], CultureInfo.InvariantCulture) : 0);
            return time.addMinutes(zone[0] == '-' ? offset : -offset);
        }
        // A time without a zone is local to the user on the epoch day.
        var wall = new DateTime(1970, 1, 1, time.Hour, time.Minute, time.Second, time.Millisecond, DateTimeKind.Utc);
        var utc = UserClock.ToUtc(wall);
        return new Time(utc.Hour, utc.Minute, utc.Second, utc.Millisecond);
    }

    // The decoder skips padding and whitespace and drops a trailing partial group.
    private static Blob Decode(string text)
    {
        var clean = new global::System.Text.StringBuilder(text.Length);
        foreach (var c in text)
        {
            if (char.IsAsciiLetterOrDigit(c) || c is '+' or '/') clean.Append(c);
            else if (c is not ('=' or ' ' or '\t' or '\n' or '\r')) throw BadBase64(c);
        }
        if (clean.Length % 4 == 1) clean.Length--;
        while (clean.Length % 4 != 0) clean.Append('=');
        return new Blob(Convert.FromBase64String(clean.ToString()));
    }
}

public partial class Exception
{
    private bool _nullMessage;
    internal bool FromUser => ExceptionOrigin.Of(this) != null;
}

public partial class DmlException
{
    // A DmlException built by user code has no DML results to report.
    private int NoDml() => FromUser && GetType() == typeof(DmlException) ? throw new UnexpectedException(getMessage()) : 1;
}
