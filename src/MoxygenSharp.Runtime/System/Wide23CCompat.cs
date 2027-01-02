using ClrType = global::System.Type;

namespace Apex.System;

// Casts and operator edge cases observed on a Salesforce org.
public static class Wide23CCompat
{
    private static TypeException Bad(string from, string to) => new($"Invalid conversion from runtime type {from} to {to}");

    // ---------- numeric casts through Object ----------

    public static ApexInteger CastInteger(object v) => OrgCCompat.CastInteger(v);
    public static ApexLong CastLong(object v) => OrgCCompat.CastLong(v);
    public static int? UnboxInteger(object v) { OrgCCompat.CastInteger(v); return Apex.ApexSharp.Extensions.ApexUnbox.ToInt(v); }
    public static ApexInteger MathInteger(object v) => ApexBoxing.Unbox(v) is double ? throw Bad("Decimal", "Integer") : OrgCCompat.CastInteger(v);
    public static ApexLong MathLong(object v) => ApexBoxing.Unbox(v) is double ? throw Bad("Decimal", "Long") : OrgCCompat.CastLong(v);
    public static int? MathUnboxInteger(object v) { MathInteger(v); return Apex.ApexSharp.Extensions.ApexUnbox.ToInt(v); }

    // ---------- operators ----------

    public static T? Need<T>(T? v) where T : struct => v ?? throw ApexBoxing.Npe();
    public static int Index(ApexInteger i) => i is null ? throw new ListException("Null list index") : (int)i;
    public static int InsertIndex(ApexInteger i) => i is null ? throw new ListException("List index out of bounds: null") : (int)i;

    private static void Compared(string s)
    {
        if (s == null) return;
        if (s.Length is not (15 or 18)) throw new StringException("Invalid id: " + s);
        foreach (var c in s) if (!char.IsAsciiLetterOrDigit(c)) throw new StringException("Invalid id: " + s);
        if (s[5] != '0' && !s.Any(char.IsAsciiDigit)) throw new StringException("Invalid id: " + s);
    }

    public static bool IdEq(ID a, string b) { Compared(b); return ApexStdlib.Eq(a, b); }
    public static bool IdEq(string a, ID b) { Compared(a); return ApexStdlib.Eq(a, b); }
    public static bool IdNeq(ID a, string b) => !IdEq(a, b);
    public static bool IdNeq(string a, ID b) => !IdEq(a, b);

    // ---------- collections ----------

    public static List<ID> CastIds(object v)
    {
        if (v is IApexView view && ApexCovariance.RootOf(view) is List<string> root && root.GetType() == typeof(List<string>))
        {
            var list = (List<ID>)ApexCovariance.Link(root, typeof(List<ID>), true);
            ((IApexView)list).Group.LazyIds = true;
            return list;
        }
        return ApexCovariance.Cast<List<ID>>(v);
    }

    // The list as it was created, when a view shows its elements in another form.
    internal static object Shown(object v)
    {
        if (v is not IApexView { Group: { Strict: true } g } view || ReferenceEquals(g.Root, view) || g.Root is not IList) return v;
        var (a, b) = (g.Root.ElementType, view.ElementType);
        if (b == typeof(object) || a == typeof(object)) return v;
        if (ApexCovariance.RankOf(a) > 0 && ApexCovariance.RankOf(b) > 0) return ApexCovariance.RankOf(a) == ApexCovariance.RankOf(b) ? v : g.Root;
        if (a == typeof(Date) && b == typeof(Datetime) || (a == typeof(string) || a == typeof(ID)) && (b == typeof(string) || b == typeof(ID))) return g.Root;
        return g.Root is List<SObject> { Untyped: true } ? g.Root : v;
    }

    internal static bool? Same(object a, object b)
    {
        Wide23CCompat.Copied(a as List<ID>); Wide23CCompat.Copied(b as List<ID>);
        var (x, y) = (Shown(a), Shown(b));
        if (ReferenceEquals(x, a) && ReferenceEquals(y, b)) return null;
        return ReferenceEquals(x, y) || ((IApexCollection)x).ApexEquals(y);
    }

    internal static int? Find<T>(List<T> list, object item)
    {
        if (item == null || Shown(list) is not IList root || ReferenceEquals(root, list)) return null;
        item = ApexBoxing.Unbox(item);
        for (var i = 0; i < root.Count; i++)
            if (ApexBoxing.Unbox(root[i]) is { } held && held.GetType() == item.GetType() && held.Equals(item)) return i;
        return -1;
    }

    private static IList Root<T>(List<T> list, object item, string verb, string prep, out object stored, out T mirrored)
    {
        if (list == null) throw ApexBoxing.Npe();
        stored = null; mirrored = default;
        if (item == null || Shown(list) is not IApexView root || ReferenceEquals(root, list)) return null;
        list.Mutable();
        ((IApexView)list).Group.Check(ApexBoxing.Unbox(item), verb, prep);
        root.TryStore(item, out stored);
        mirrored = ApexCovariance.Mirror<T>(stored);
        return (IList)root;
    }

    private static T Plain<T>(object item) => ApexCovariance.Mirror<T>(item);

    public static void Add<T>(List<T> list, object item)
    {
        if (Root(list, item, "adding", "to", out var stored, out var m) == null) { list.add(Plain<T>(item)); return; }
        list.ViewAdd(list.Count, m, stored);
    }

    public static void Insert<T>(List<T> list, int index, object item)
    {
        if (Root(list, item, "adding", "to", out var stored, out var m) == null) { list.add(index, Plain<T>(item)); return; }
        if (index < 0 || index >= list.Count) throw new ArgumentOutOfRangeException("index", index, "List index out of bounds: " + index);
        list.ViewAdd(index, m, stored);
    }

    public static T Set<T>(List<T> list, int index, object item)
    {
        if (Root(list, item, "adding", "to", out var stored, out var m) == null) return list.set(index, Plain<T>(item));
        var previous = list[index];
        list.ViewSet(index, m, stored);
        return previous;
    }

    public static T Assign<T>(List<T> list, int index, object item)
    {
        if (Root(list, item, "adding", "to", out var stored, out var m) == null) return list[index] = Plain<T>(item);
        if ((uint)index >= (uint)list.Count) list[index] = m;
        list.ViewSet(index, m, stored);
        return m;
    }

    public static global::System.Collections.Generic.List<T> Copied<T>(global::System.Collections.Generic.List<T> items)
    {
        if (items is IApexView { Group: { Strict: true } g } view && !ReferenceEquals(g.Root, view))
        {
            if (g.LazyIds && g.Root is List<string> texts) foreach (var t in texts) if (t != null) ID.valueOf(t);
            if (g.Root is List<SObject> { Untyped: true } rows && typeof(SObject).IsAssignableFrom(typeof(T)) && typeof(T) != typeof(SObject))
                foreach (var r in rows) if (r != null && r is not T) throw new TypeException($"Collection store exception adding all List<SObject> to List<{typeof(T).Name}>");
        }
        return items ?? new global::System.Collections.Generic.List<T>();
    }

    internal static object Put(string type, string name, object value) =>
        value is Date d && name != null && SoqlCompat.Field(type, name)?.getType() == DisplayType.DATETIME ? d.toDatetime() : value;

    internal static global::System.Exception LoopError(string from, string to) =>
        new InvalidOperationException($"Dynamic query yields incompatible SObject type {from} for loop variable of type {to}");
    internal static bool IsLoopError(global::System.Exception e) => e is InvalidOperationException && e.Message.StartsWith("Dynamic query yields incompatible SObject type ", StringComparison.Ordinal);
}

public static partial class ApexCovariance
{
    internal static int RankOf(ClrType t) => Rank(t);
}

public sealed partial class ID
{
    private ID(string raw, bool _) { value = raw; }
    internal static ID RawText(string raw) => new(raw, true);
}

public sealed partial class Time
{
    private static Time Moved(Time t, long? ms, int sign)
    {
        if (t == null) throw ApexBoxing.Npe();
        if (ms == null) throw new NullPointerException("Argument cannot be null.");
        return Wide21CCompat.Shift(t, sign * (long)unchecked((int)ms.Value));
    }

    public static Time operator +(Time t, int ms) => Moved(t, ms, 1);
    public static Time operator -(Time t, int ms) => Moved(t, ms, -1);
    public static Time operator +(Time t, long ms) => Moved(t, ms, 1);
    public static Time operator -(Time t, long ms) => Moved(t, ms, -1);
    public static Time operator +(Time t, ApexInteger ms) => Moved(t, ms is null ? null : (int)ms, 1);
    public static Time operator -(Time t, ApexInteger ms) => Moved(t, ms is null ? null : (int)ms, -1);
    public static Time operator +(Time t, ApexLong ms) => Moved(t, ms is null ? null : (long)ms, 1);
    public static Time operator -(Time t, ApexLong ms) => Moved(t, ms is null ? null : (long)ms, -1);
}

public partial class List<T> : IViewOrigins
{
    object[] IViewOrigins.Origins => origins;
    object IViewOrigins.Mirrored(int i) => mirrors[i];
    bool IViewOrigins.Fresh(int i, out object item) { item = freshItem; return i == freshAt; }

    private object[] origins;
    private T[] mirrors;

    private static readonly bool Narrowed = typeof(T) != typeof(SObject) && typeof(SObject).IsAssignableFrom(typeof(T));

    private void Remember(IList source)
    {
        origins = new object[source.Count];
        mirrors = new T[source.Count];
        for (var i = 0; i < source.Count; i++) { origins[i] = source[i]; mirrors[i] = base[i]; }
    }

    private void Mirror(IApexView source)
    {
        var items = (IList)source;
        base.Clear();
        origins = null; mirrors = null;
        for (var i = 0; i < items.Count; i++) base.Add(ApexCovariance.Mirror<T>(items[i]));
        if (source.ElementType != typeof(T) && typeof(T) != typeof(object) && source.ElementType != typeof(object) &&
            (typeof(T) == typeof(ID) && source.ElementType == typeof(string) || typeof(T) == typeof(Datetime) && source.ElementType == typeof(Date) || Narrowed && source is List<SObject> { Untyped: true } || ApexCovariance.RankOf(typeof(T)) > 0 && ApexCovariance.RankOf(source.ElementType) > 0)) Remember(items);
    }

    // Writes made through a view keep the untouched elements of the original list.
    private bool Restore(IApexView source)
    {
        if (source is not IViewOrigins { Origins: { } held } from || views == null || !ReferenceEquals(views.Root, this)) return false;
        var items = (IList)source;
        var used = new bool[held.Length];
        var shift = 0;
        base.Clear();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (from.Fresh(i, out var fresh)) { base.Add((T)fresh); shift = items.Count - held.Length; continue; }
            var at = -1;
            foreach (var k in new[] { i - shift, i, i + 1, i - 1 })
                if (k >= 0 && k < held.Length && !used[k] && ReferenceEquals(from.Mirrored(k), item)) { at = k; break; }
            if (at < 0 && item != null && !typeof(T).IsValueType)
                for (var k = 0; k < held.Length; k++)
                    if (!used[k] && ReferenceEquals(from.Mirrored(k), item)) { at = k; break; }
            if (at < 0) { base.Add(ApexCovariance.Mirror<T>(item)); continue; }
            used[at] = true;
            shift = i - at;
            base.Add((T)held[at]);
        }
        return true;
    }

    private object freshItem;
    private int freshAt = -1;

    internal void ViewAdd(int index, T item, object stored)
    {
        Store(default);
        Insert(index, item); Changed();
        freshAt = index; freshItem = stored;
        try { Sync(); } finally { freshAt = -1; }
    }

    internal void ViewSet(int index, T item, object stored)
    {
        Store(default);
        base[index] = item;
        freshAt = index; freshItem = stored;
        try { Sync(); } finally { freshAt = -1; }
    }

    private T Read(int index)
    {
        var item = base[index];
        if (views == null || origins == null || index >= origins.Length || origins[index] == null) return item;
        if (views.LazyIds && origins[index] is string text && ReferenceEquals(mirrors[index], item)) return (T)(object)ID.valueOf(text);
        if (Narrowed && item == null && origins[index] is SObject row && views.Root is List<SObject> { Untyped: true })
            throw new TypeException($"Invalid conversion from runtime type {row.ApiName} to {typeof(T).Name}");
        return item;
    }

    private T LoopRead(int index)
    {
        if (Narrowed && views != null && origins != null && index < origins.Length && base[index] == null && origins[index] is SObject row && views.Root is List<SObject> { Untyped: true })
            throw Wide23CCompat.LoopError(row.ApiName, typeof(T).Name);
        return Read(index);
    }

    internal SObject Hidden(int index) =>
        Narrowed && origins != null && index < origins.Length && views?.Root is List<SObject> { Untyped: true } ? origins[index] as SObject : null;

    internal bool SortOrigins()
    {
        if (views is not { LazyIds: true } || views.Root is not List<string> root) return false;
        root.sort();
        return true;
    }
}

internal interface IViewOrigins
{
    object[] Origins { get; }
    object Mirrored(int i);
    bool Fresh(int i, out object item);
}
