using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Collections.Concurrent;

namespace Apex.System;

// Backs System.Label.get and System.Label.translationExists.
public static class Wide5ALabels
{
    private static readonly ConcurrentDictionary<string, string> Labels = new(global::System.StringComparer.OrdinalIgnoreCase);

    public static void Register(string name, string value) => Labels[name] = value;

    public static string get(string ns, string name, string language = null) =>
        name != null && Labels.TryGetValue(name, out var value) ? value : throw new InvalidParameterValueException("Invalid or non-existent label: " + name);

    public static bool translationExists(string ns, string name, string language)
    {
        get(ns, name);
        return string.Equals(language, "en_US", global::System.StringComparison.OrdinalIgnoreCase);
    }
}

public static class Wide5AObject
{
    public static string Text(object value) => global::Apex.ApexSharp.Extensions.ObjectExtensions.toString(value);

    // Orgs with the feature enabled get a USER_MODE access level; the runtime keeps the base level.
    public static System.AccessLevel withPermissionSetId(this System.AccessLevel level, ID permissionSetId) => level == System.AccessLevel.SYSTEM_MODE ? throw new SecurityException("Cannot use permission set elevation on SYSTEM_MODE") : level;
    public static System.AccessLevel withPermissionSetId(this System.AccessLevel level, string permissionSetId) => level == System.AccessLevel.SYSTEM_MODE ? throw new SecurityException("Cannot use permission set elevation on SYSTEM_MODE") : level;

    // A user class may declare its own addError method.
    internal static bool UserAddError(object target, object first, object second, object third)
    {
        var count = third != null ? 3 : second != null ? 2 : 1;
        var all = new[] { first, second, third };
        var methods = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase).Where(x => x.Name.Equals("addError", StringComparison.OrdinalIgnoreCase)).ToList();
        var method = methods.FirstOrDefault(x => x.GetParameters().Length == count) ?? methods.FirstOrDefault(x => x.GetParameters().Length > count && x.GetParameters().Length <= 3);
        if (method == null) return false;
        var args = method.GetParameters().Select((p, i) => ClassStubs.Convert(all[i], p.ParameterType)).ToArray();
        try { method.Invoke(target, args); }
        catch (TargetInvocationException e) when (e.InnerException != null) { global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw(); }
        return true;
    }

    // A cast whose failure is inspected reports the original type of an upcast collection.
    public static T Down<T>(object value) where T : class
    {
        if (value is not T) value = Wide8BCompat.RecordView<T>(IterableOrigin.Of(value));
        if (value is IApexView && value is not T) throw new TypeException($"Invalid conversion from runtime type {ApexCovariance.RuntimeName(value)} to {ApexCovariance.Name(typeof(T))}");
        return (T)value;
    }

    public static T Arg<T>(object value) => value is T same ? same : value == null ? default : value is Date d && typeof(T) == typeof(Datetime) ? (T)(object)d.toDatetime() : (T)ClassStubs.Convert(value, typeof(T));

    // Renders a CLR generic type name such as Apex.System.List`1[Apex.SObjects.Account].
    internal static string ClrName(string name, Func<string, string> simple)
    {
        var i = 0;
        return Parse(name, ref i, simple);
    }

    private static string Parse(string s, ref int i, Func<string, string> simple)
    {
        var start = i;
        while (i < s.Length && s[i] is not ('`' or ',' or ']')) i++;
        var head = s.Substring(start, i - start).Trim();
        if (i >= s.Length || s[i] != '`') return head == "System.Object" ? "ANY" : simple(head);
        while (i < s.Length && s[i] != '[') i++;
        i++;
        var args = new List<string>();
        while (i < s.Length && s[i] != ']')
        {
            args.add(Parse(s, ref i, simple));
            if (i < s.Length && s[i] == ',') i++;
        }
        i++;
        return simple(head) + "<" + string.Join(",", args) + ">";
    }

    internal static StringException RegexError(string pattern, ArgumentException e)
    {
        if (e is RegexParseException { Error: RegexParseError.QuantifierAfterNothing } p && p.Offset > 0 && p.Offset <= pattern.Length && pattern[p.Offset - 1] is '*' or '+' or '?')
            return new StringException($"Invalid regex: Dangling meta character '{pattern[p.Offset - 1]}' near index {p.Offset - 1}\n{pattern}\n{new string(' ', p.Offset - 1)}^");
        return null;
    }
}

public partial class HttpRequest
{
    private bool methodSet;
    public override string ToString() => $"System.HttpRequest[Endpoint={endpointValue ?? "null"}, Method={getMethod() ?? "null"}]";
}

public partial class HttpResponse
{
    public override string ToString() => $"System.HttpResponse[Status={status ?? "null"}, StatusCode={statusCode}]";
}

public static partial class JSON
{
    private static readonly ConditionalWeakTable<Map<string, object>, List<string>> RepeatedKeys = new();

    private static void NoteRepeatedKey(Map<string, object> map, string key) => RepeatedKeys.GetValue(map, _ => new List<string>()).add(key);

    // Apex classes reject a member given twice, whatever its casing.
    private static void CheckRepeatedKeys(global::System.Type type, Map<string, object> fields, BindingFlags flags)
    {
        if (type == null || type.Assembly == typeof(JSON).Assembly) return;
        var repeated = RepeatedKeys.TryGetValue(fields, out var r) ? r : null;
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in fields.keySet())
        {
            if (string.IsNullOrEmpty(key)) continue;
            if (seen.Add(key) && repeated?.contains(key) != true) continue;
            for (var t = type; t != null && t != typeof(object); t = t.BaseType)
                if (t.GetMembers(flags).Any(m => m is FieldInfo or PropertyInfo && string.Equals(JsonName(m.Name), key, StringComparison.OrdinalIgnoreCase)))
                    throw new JSONException("Duplicate field: " + ApexTypeName(type) + "." + key);
        }
    }
}

public static partial class ApexCovariance
{
    // Converting List<String> to List<Id> validates every element.
    private static void CheckIds(IApexView root, global::System.Type target)
    {
        if (target != typeof(List<ID>) || root is not List<string> texts) return;
        foreach (var text in texts)
            if (!string.IsNullOrEmpty(text)) ID.valueOf(text);
    }
}

public partial class SObject
{
    private static readonly string[] Industries = ("Agriculture|Apparel|Banking|Biotechnology|Chemicals|Communications|Construction|Consulting|Education|Electronics|Energy|Engineering|Entertainment|Environmental|Finance|Food & Beverage|Government|Healthcare|Hospitality|Insurance|Machinery|Manufacturing|Media|Not For Profit|Other|Recreation|Retail|Shipping|Technology|Telecommunications|Transportation|Utilities").Split('|');

    // Saved picklist values take the declared spelling.
    internal void NormalizeSaved(SObject record)
    {
        List<(string, object)> changes = null;
        foreach (var pair in record.fields)
        {
            if (pair.Value == null || !fields.TryGetValue(pair.Key, out var v)) continue;
            if (v is string text && text.Length is > 0 and <= 255 && pair.Key is not ("Id" or "Name"))
            {
                var f = FormulaRuntime.FlowField(ApiName, pair.Key);
                if (f == null || f.getType() != DisplayType.PICKLIST) continue;
                var trimmed = text.Trim();
                IEnumerable<string> choices = f.getPicklistValues().Select(e => e.getValue());
                // The built-in Industry list is abbreviated; standard orgs ship these values.
                if (pair.Key == "Industry" && ApiName is "Account" or "Lead") choices = choices.Concat(Industries);
                foreach (var declared in choices)
                {
                    if (!string.Equals(declared, trimmed, StringComparison.OrdinalIgnoreCase)) continue;
                    if (declared != text) (changes ??= new()).Add((pair.Key, declared));
                    break;
                }
            }
        }
        if (changes != null) foreach (var (k, v) in changes) fields[k] = v;
    }
}
