using System.Collections;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using ClrType = global::System.Type;

namespace Apex.System;

// String.valueOf and string conversion as user Apex sees them.
public static partial class ApexText
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    private sealed class Shape
    {
        public MethodInfo Custom;
        public (string Name, Func<object, object> Read)[] Fields;
    }

    private static readonly ConditionalWeakTable<ClrType, Shape> Shapes = new();

    private static readonly ConditionalWeakTable<Assembly, object> Referencing = new();

    private static bool References(Assembly assembly) =>
        (bool)Referencing.GetValue(assembly, a => a.GetReferencedAssemblies().Any(r => r.Name == typeof(ApexText).Assembly.GetName().Name));

    private static bool IsUser(ClrType type) =>
        type.IsClass && type.Assembly != typeof(ApexText).Assembly && !typeof(global::System.Exception).IsAssignableFrom(type) &&
        !typeof(SObject).IsAssignableFrom(type) && !typeof(Delegate).IsAssignableFrom(type) && type.Namespace != "Moxygen" &&
        References(type.Assembly);

    // Iterating a child relationship that has no rows runs no iterations.
    public static IEnumerable<T> Children<T>(IEnumerable<T> rows) => rows ?? Enumerable.Empty<T>();

    public static bool Missing(object source, object key) => source is IDictionary map && (key == null ? source is not INullKeyMap { HasNullKey: true } : !map.Contains(key));

    // String.valueOf(null) is null in Apex.
    public static string ValueOf(object value) => value is Date day ? day + " 00:00:00" : value is SObject or Exception or AggregateResult or System.AccessLevel ? Format(value) : value == null ? null : ApexBoxing.Unbox(value) is bool b ? (b ? "true" : "false") : ApexBoxing.Unbox(value) is decimal m ? Wide15ADecimal.TextOf(value) ?? DoubleDecimal.Text(m) : ApexBoxing.Unbox(value) is double d ? DoubleFormat.Text(d) : String.valueOf(value);
    public static string ValueOf(Date value) => String.valueOf(value);

    // Aggregates and currency fields hold decimals that Apex lets callers cast to Double.
    public static double? ToNullableDouble(object value) => value == null ? null : ToDouble(ApexBoxing.Unbox(value));

    public static double ToDouble(object value) => value switch
    {
        null => 0,
        decimal or int or long or float => Convert.ToDouble(value, CultureInfo.InvariantCulture),
        _ => (double)value
    };

    private static readonly global::System.Text.RegularExpressions.Regex CastError = new(@"Unable to cast object of type '([^']+)' to type '([^']+)'");

    private static readonly ConditionalWeakTable<Assembly, Dictionary<string, List<ClrType>>> NestedTypes = new();

    private static ClrType Outermost(ClrType type) => type.DeclaringType == null ? type : Outermost(type.DeclaringType);

    private static Dictionary<string, List<ClrType>> NestedIn(Assembly assembly) => NestedTypes.GetValue(assembly, a =>
    {
        ClrType[] types;
        try { types = a.GetTypes(); }
        catch (ReflectionTypeLoadException e) { types = e.Types.Where(t => t != null).ToArray(); }
        var top = new HashSet<string>(types.Where(t => !t.IsNested).Select(t => t.Name));
        return types.Where(t => t.IsNested && !top.Contains(t.Name)).GroupBy(t => t.Name).ToDictionary(g => g.Key, g => new List<ClrType>(g));
    });

    internal static string CastMessage(string message, global::System.Exception error = null)
    {
        var m = CastError.Match(message ?? "");
        if (!m.Success) return message;
        if (m.Groups[2].Value.StartsWith("System.Nullable`1[")) return CastMessage(message.Replace(m.Groups[2].Value, Wide16ACompat.Unnullable(m.Groups[2].Value)), error);
        if (m.Groups[1].Value.Contains('`') || m.Groups[2].Value.Contains('`'))
        {
            static bool Collection(string n) => !n.Contains('`') || global::System.Text.RegularExpressions.Regex.IsMatch(n, @"^Apex\.System\.(List|Set|Map)`");
            if (!Collection(m.Groups[1].Value) || !Collection(m.Groups[2].Value)) return message;
            return $"Invalid conversion from runtime type {Wide5AObject.ClrName(m.Groups[1].Value, n => CastName(n, null))} to {Wide5AObject.ClrName(m.Groups[2].Value, n => CastName(n, null))}";
        }
        var frame = error == null ? null : new global::System.Diagnostics.StackTrace(error, false).GetFrames()
            .Select(f => f.GetMethod()?.DeclaringType)
            .FirstOrDefault(t => t != null && t.Namespace != "Moxygen" && !t.Assembly.IsDynamic && t.Assembly != typeof(ApexText).Assembly && References(t.Assembly));
        return $"Invalid conversion from runtime type {CastName(m.Groups[1].Value, frame)} to {CastName(m.Groups[2].Value, frame)}";
    }

    private static string CastName(string name, ClrType frame)
    {
        switch (name)
        {
            case "System.Int32": return "Integer";
            case "System.Int64": return "Long";
            case "Apex.System.ID": return "Id";
        }
        if (!name.Contains('.') && frame != null)
        {
            // The runtime reports nested types by their simple name; prefer the one nearest the failing cast.
            var matches = NestedIn(frame.Assembly).TryGetValue(name, out var found) ? found : null;
            if (matches != null)
            {
                var outer = frame;
                while (outer.DeclaringType != null) outer = outer.DeclaringType;
                var near = matches.FirstOrDefault(t => Outermost(t) == outer) ?? (matches.Count == 1 ? matches[0] : null);
                if (near != null) return ApexExceptions.QualifiedName(near);
            }
        }
        var dot = name.LastIndexOf('.');
        return Wide16ACompat.CastName(name, (dot < 0 ? name : name.Substring(dot + 1)).Replace('+', '.'));
    }

    public static string Format(object value) => Format(value, null);

    private static string Format(object value, HashSet<object> path)
    {
        switch (value)
        {
            case null: return "null";
            case string s: return s;
            case bool b: return b ? "true" : "false";
            case double d: return DoubleFormat.Text(d);
            case decimal m: return Wide15ADecimal.TextOf(value) ?? DoubleDecimal.Text(m);
            case Date day: return day + " 00:00:00";
            case System.AccessLevel level: return Wide11ACompat.LevelText(level);
            case Exception error:
                var user = error.GetType().Assembly != typeof(ApexText).Assembly;
                var message = user ? error.StoredMessage() : error.getMessage();
                if (message != null && message.StartsWith("Exception of type '", StringComparison.Ordinal)) message = "Script-thrown exception";
                return (user ? error.GetType().Name : ApexExceptions.TypeName(error.GetType())) + (user ? ErrorFields(error, path) : ": ") + message;
            case AggregateResult aggregate: return "AggregateResult:{" + string.Join(", ", Entries(aggregate.UserPopulatedFields()).Select(e => Format(e.Key, path) + "=" + Format(e.Value, path))) + "}";
            case SObject record:
                path ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
                if (!path.Add(record)) return "(already output)";
                try { return record.ApiName + ":{" + string.Join(", ", record.TextFields().Select(f => f.Key + "=" + (f.Value is Address place ? place.Listed() : Format(f.Value, path)))) + "}"; }
                finally { path.Remove(record); }
            case IDictionary map and IApexCollection:
                var entries = Wide22CCompat.Distinct(Entries(map).ToList(), e => e.Key);
                if (map is INullKeyEntry { HasNullKey: true } held) entries.Insert(0, new DictionaryEntry(null, held.NullKeyValue));
                return "{" + Shown(Sorted(entries, e => e.Key).Select(e => Format(e.Key, path) + "=" + (e.Value is Address place ? place.Listed() : Format(e.Value, path)))) + "}";
            case IEnumerable items and IApexCollection:
                var all = ((IEnumerable)Wide23CCompat.Shown(items)).Cast<object>();
                var text = Shown((items is IList ? all : Sorted(Wide22CCompat.Distinct(all.ToList(), i => i), i => i)).Select(i => Format(i, path)));
                return items is IList ? "(" + text + ")" : "{" + text + "}";
        }

        var type = value.GetType();
        var stub = ClassStubs.Any && ClassStubs.IsStub(value);
        if (stub && type.Assembly.IsDynamic) type = type.BaseType;
        if (!IsUser(type)) return Convert.ToString(value, CultureInfo.InvariantCulture);
        var shape = Shapes.GetValue(type, Describe);
        if (shape.Custom != null && !stub)
        {
            try { return (string)shape.Custom.Invoke(value, null); }
            catch (TargetInvocationException e) when (e.InnerException != null)
            {
                global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        path ??= new HashSet<object>(ReferenceEqualityComparer.Instance);
        if (!path.Add(value)) return "(already output)";
        try
        {
            if (stub)
            {
                var members = shape.Fields.Select(f => (Name: f.Name.Contains('.') ? f.Name : type.Name + "." + f.Name, f.Read)).ToList();
                members.Add(("stubProvider", ClassStubs.ProviderOf));
                return type.Name + "__sfdc_ApexStub:[" + string.Join(", ", members.OrderBy(f => f.Name, StringComparer.Ordinal).Select(f => f.Name + "=" + Format(f.Read(value), path))) + "]";
            }
            return type.Name + ":[" + string.Join(", ", shape.Fields.Select(f => f.Name + "=" + Format(f.Read(value), path))) + "]";
        }
        finally { path.Remove(value); }
    }


    // Apex prints at most ten elements of a collection.
    private static string Shown(IEnumerable<string> parts)
    {
        var shown = parts.Take(11).ToList();
        if (shown.Count > 10) shown[10] = "...";
        return string.Join(", ", shown);
    }

    private static bool Sortable(object v) => v is null or string or ID or bool or Date or Datetime || SoqlCompat.IsNumber(v);

    // Maps and sets print primitive keys in ascending order.
    private static IEnumerable<T> Sorted<T>(global::System.Collections.Generic.List<T> items, Func<T, object> key)
    {
        if (items.Count < 2) return items;
        var first = items.Select(i => ApexBoxing.Unbox(key(i))).FirstOrDefault(k => k != null);
        if (first == null || !items.All(i => ApexBoxing.Unbox(key(i)) is var k && (k == null || Sortable(k) && (k.GetType() == first.GetType() || SoqlCompat.IsNumber(k) && SoqlCompat.IsNumber(first))))) return items;
        return items.OrderBy(i => ApexBoxing.Unbox(key(i)), Comparer<object>.Create(Compare));
    }

    private static int Compare(object a, object b) => (a, b) switch
    {
        (null, null) => 0,
        (null, _) => -1,
        (_, null) => 1,
        (Date x, Date y) => x.CompareTo(y),
        (Datetime x, Datetime y) => x.getTime().CompareTo(y.getTime()),
        (bool x, bool y) => x.CompareTo(y),
        _ when SoqlCompat.IsNumber(a) => Convert.ToDouble(a).CompareTo(Convert.ToDouble(b)),
        _ => string.CompareOrdinal(a.ToString(), b.ToString()),
    };

    private static IEnumerable<DictionaryEntry> Entries(IDictionary map)
    {
        var e = map.GetEnumerator();
        while (e.MoveNext()) yield return e.Entry;
    }

    private static Shape Describe(ClrType type)
    {
        var shape = new Shape();
        var fields = new List<(string, Func<object, object>)>();
        for (var t = type; t != null && t != typeof(object) && t.Assembly != typeof(ApexText).Assembly; t = t.BaseType)
        {
            var custom = t.GetMethod("toString", Members, null, ClrType.EmptyTypes, null);
            if (shape.Custom == null && custom != null && custom.ReturnType == typeof(string)) shape.Custom = custom;
            var prefix = t == type ? "" : t.Name + ".";
            var own = t.GetFields(Members);
            var props = t.GetProperties(Members);
            var seen = new HashSet<string>();
            foreach (var f in own)
            {
                var name = f.Name;
                if (name.StartsWith('<'))
                {
                    var end = name.IndexOf(">k__BackingField", StringComparison.Ordinal);
                    if (end < 0) continue;
                    name = name.Substring(1, end - 1);
                }
                else if (name.StartsWith("__backing_", StringComparison.Ordinal)) name = name.Substring(10);
                else if (name.StartsWith('_') && props.Any(p => p.Name == name.Substring(1))) name = name.Substring(1);
                if (seen.Add(name)) fields.Add((prefix + name, f.GetValue));
            }
            // Properties without storage still appear, with a null value.
            foreach (var prop in props)
                if (prop.GetIndexParameters().Length == 0 && seen.Add(prop.Name)) fields.Add((prefix + prop.Name, _ => null));
        }

        shape.Fields = fields.OrderBy(f => f.Item1, StringComparer.Ordinal).ToArray();
        return shape;
    }
}

public partial class List<T>
{
    public override string ToString() => ApexText.Format(this);
}

public partial class Set<T>
{
    public override string ToString() => ApexText.Format(this);
}

public partial class Map<TKey, TValue>
{
    public override string ToString() => ApexText.Format(this);
}

// Apex source of every class in the project, including classes that did not compile.
public static class ApexClassSources
{
    public static readonly Dictionary<string, string> Bodies = new(StringComparer.OrdinalIgnoreCase);

    public static readonly Dictionary<string, string> Triggers = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string packed)
    {
        using var input = new global::System.IO.Compression.GZipStream(new global::System.IO.MemoryStream(Convert.FromBase64String(packed)), global::System.IO.Compression.CompressionMode.Decompress);
        using var reader = new global::System.IO.StreamReader(input);
        foreach (var pair in global::System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(reader.ReadToEnd()))
            if (pair.Key.EndsWith(".trigger")) Triggers[pair.Key[..^8]] = pair.Value;
            else Bodies[pair.Key] = pair.Value;
    }
}
