using System.Collections.Concurrent;
using ClrType = global::System.Type;

namespace Apex.System;

// Marks a class that reaches Comparable only through a user interface.
[AttributeUsage(AttributeTargets.Class, Inherited = true)]
public sealed class ApexIndirectComparableAttribute : Attribute { }

internal interface IApexView
{
    ApexViewGroup Group { get; set; }
    ClrType ElementType { get; }
    ClrType KeyType { get; }
    ClrType CollectionType { get; }
    IApexView NewEmpty();
    void CopyFrom(IApexView source);
    bool TryStore(object value, out object stored);
    IEnumerable<object> Items();
}

// C# generic classes are invariant, so one Apex collection seen through several
// static types is kept as a group of mirrors that are synchronized on every write.
internal sealed class ApexViewGroup
{
    public IApexView Root;
    public bool Strict;
    public bool LazyIds;
    public readonly global::System.Collections.Generic.List<IApexView> Views = new();

    public IApexView Find(ClrType type)
    {
        foreach (var v in Views) if (v.CollectionType == type) return v;
        return null;
    }

    public void Sync(IApexView source)
    {
        if (source is IViewOrigins { Origins: not null } && Strict) { Root.CopyFrom(source); source = Root; }
        foreach (var v in Views) if (!ReferenceEquals(v, source)) v.CopyFrom(source);
    }

    public void Check(object value, string verb, string prep)
    {
        if (!Strict || Root.TryStore(value, out _)) return;
        throw new TypeException($"Collection store exception {verb} {ApexCovariance.RuntimeName(value)} {prep} {ApexCovariance.Name(Root.CollectionType)}");
    }

    public void CheckAll(IEnumerable values)
    {
        if (!Strict || values == null) return;
        foreach (var value in values)
        {
            if (Root.TryStore(value, out _)) continue;
            var from = values is IApexView view ? ApexCovariance.Name(ApexCovariance.RootOf(view).CollectionType) : "List<ANY>";
            throw new TypeException($"Collection store exception adding all {from} to {ApexCovariance.Name(Root.CollectionType)}");
        }
    }
}

public partial class List<T> : IApexView, Iterable<T>
{
    private ApexViewGroup views;

    ApexViewGroup IApexView.Group { get => views; set => views = value; }
    ClrType IApexView.ElementType => typeof(T);
    ClrType IApexView.KeyType => null;
    ClrType IApexView.CollectionType => typeof(List<T>);
    IApexView IApexView.NewEmpty() => new List<T>();
    IEnumerable<object> IApexView.Items() { foreach (var item in this) yield return item; }
    bool IApexView.TryStore(object value, out object stored) => ApexCovariance.TryConvert(value, typeof(T), true, out stored);

    void IApexView.CopyFrom(IApexView source)
    {
        if (!Restore(source)) Mirror(source);
    }

    private void Store(T item) { Mutable(); if (Frozen) throw new FinalException("Collection is read-only"); views?.Check(item, "adding", "to"); }
    private void Sync() => views?.Sync(this);

    public new T this[int index]
    {
        get => (uint)index < (uint)Count ? (origins == null ? base[index] : Read(index)) : throw OutOfBounds(index);
        set
        {
            Mutable();
            if ((uint)index >= (uint)Count) throw OutOfBounds(index);
            if (views == null) { base[index] = value; return; }
            Store(value);
            base[index] = value;
            Sync();
        }
    }

    private static ArgumentOutOfRangeException OutOfBounds(int index) => new("index", index, "Index was out of range. Must be non-negative and less than the size of the collection.");

    internal void RawSet(int index, T item) => base[index] = item;
    internal void RawSync() => Sync();

    // A clone keeps the runtime type of the original.
    internal List<T> SameShape(List<T> copy)
    {
        copy.Declared = Declared;
        if (views == null || !views.Strict || ReferenceEquals(views.Root, this)) return copy;
        var root = views.Root.NewEmpty();
        root.CopyFrom(origins != null ? views.Root : copy);
        var linked = (List<T>)ApexCovariance.Link(root, typeof(List<T>), true);
        linked.views.LazyIds = views.LazyIds;
        if (root is List<SObject> made && views.Root is List<SObject> was) made.Untyped = was.Untyped;
        return linked;
    }
}

public partial class Set<T> : Iterable<T> { }

public partial class Map<TKey, TValue> : IApexView
{
    private ApexViewGroup views;

    ApexViewGroup IApexView.Group { get => views; set => views = value; }
    ClrType IApexView.ElementType => typeof(TValue);
    ClrType IApexView.KeyType => typeof(TKey);
    ClrType IApexView.CollectionType => typeof(Map<TKey, TValue>);
    IApexView IApexView.NewEmpty() => new Map<TKey, TValue>();
    IEnumerable<object> IApexView.Items() { foreach (var item in AllValues) yield return item; }
    bool IApexView.TryStore(object value, out object stored) => ApexCovariance.TryConvert(value, typeof(TValue), true, out stored);

    void IApexView.CopyFrom(IApexView source)
    {
        Clear();
        foreach (DictionaryEntry e in (IDictionary)source)
            base[ApexCovariance.Mirror<TKey>(e.Key)] = ApexCovariance.Mirror<TValue>(e.Value);
        AdoptNullKey(source);
        if (keyViews != null) KeysReplaced();
    }

    private void Store(TValue item) => views?.Check(item, "putting", "into");
    private void Sync() => views?.Sync(this);

    public new TValue this[TKey key]
    {
        get => key is null ? (hasNullKey ? nullKeyValue : throw new KeyNotFoundException()) : base[key];
        set
        {
            if (views == null) { RawPut(key, value); return; }
            Store(value);
            RawPut(key, value);
            Sync();
        }
    }

    internal Map<TKey, TValue> SameShape(Map<TKey, TValue> copy)
    {
        copy.Declared = Declared;
        if (views == null || !views.Strict || ReferenceEquals(views.Root, this)) return copy;
        var root = views.Root.NewEmpty();
        root.CopyFrom(copy);
        return (Map<TKey, TValue>)ApexCovariance.Link(root, typeof(Map<TKey, TValue>), true);
    }
}

public static partial class ApexCovariance
{
    private static readonly ConcurrentDictionary<(ClrType, ClrType), bool> Upcasts = new();

    internal static List<T> Values<T>(IApexView root)
    {
        var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(root.ElementType));
        foreach (var item in root.Items()) list.Add(item);
        return Up<List<T>>(list);
    }

    internal static IApexView RootOf(IApexView view) => view.Group?.Root ?? view;

    internal static bool SameCollection(object left, object right) =>
        left is IApexView a && right is IApexView b && a.Group != null && ReferenceEquals(a.Group, b.Group)
        || left != null && right != null && ReferenceEquals(IterableOrigin.Of(left), IterableOrigin.Of(right));

    // Implicit conversion at an assignment, argument or return.
    public static T Up<T>(object value) where T : class
    {
        if (value == null) return null;
        if (value is T same) return same;
        if (value is IApexView view && IsCollection(typeof(T)))
        {
            var root = RootOf(view);
            CheckIds(root, typeof(T));
            var strict = view.Group?.Strict ?? (root.CollectionType == typeof(T) || CanUpcast(root.CollectionType, typeof(T)));
            if (view.Group == null && !strict) return (T)Copy(view, typeof(T));
            return (T)Link(view, typeof(T), strict);
        }

        return Cast<T>(value);
    }

    // Implicit conversion to Iterable<T> from a List or Set of a narrower element type.
    public static Iterable<T> UpIterable<T>(object value)
    {
        if (value == null) return null;
        if (value is Iterable<T> same) return same;
        if (value is IApexView) return Up<List<T>>(value);
        var list = new List<T>();
        foreach (var item in Enumerate(value)) list.add((T)Loose(item, typeof(T)));
        return IterableOrigin.Track(list, value);
    }

    // Iterator<X> viewed as Iterator<Y>.
    public static Iterator<T> UpIterator<T>(object value)
    {
        if (value == null) return null;
        if (value is Iterator<T> same) return same;
        var type = value.GetType();
        var more = type.GetMethod("hasNext", global::System.Type.EmptyTypes);
        var take = type.GetMethod("next", global::System.Type.EmptyTypes);
        if (more == null || take == null) throw new TypeException($"Invalid conversion from runtime type {RuntimeName(value)} to {Name(typeof(Iterator<T>))}");
        object Call(global::System.Reflection.MethodInfo method)
        {
            try { return method.Invoke(value, null); }
            catch (global::System.Reflection.TargetInvocationException e) when (e.InnerException != null)
            {
                global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e.InnerException).Throw();
                throw;
            }
        }

        return new CustomIterator<T>(() => (bool)Call(more), () => (T)Loose(Call(take), typeof(T)));
    }

    // Explicit (List<X>) or (Map<K, V>) cast.
    public static T Cast<T>(object value) where T : class
    {
        if (value == null) return null;
        var target = typeof(T);
        if (value is not T) value = Wide8BCompat.RecordView<T>(IterableOrigin.Of(value));
        if (value is not IApexView view)
        {
            if (value is T exact) return exact;
            if (value is IEnumerable items && value is not string && value is not IDictionary && value is not IApexCollection && Definition(target) == typeof(List<>))
            {
                var list = (IList)Activator.CreateInstance(target);
                var element = target.GetGenericArguments()[0];
                foreach (var item in items) list.Add(Loose(item, element));
                return (T)list;
            }

            throw new TypeException($"Invalid conversion from runtime type {RuntimeName(value)} to {Name(target)}");
        }

        var root = RootOf(view);
        if (root.CollectionType == target) return (T)root;
        CheckIds(root, target);
        var existing = view.Group?.Find(target);
        if (existing != null) return (T)existing;
        if (target == typeof(List<AggregateResult>) && root is IList records && root.CollectionType == typeof(List<SObject>) &&
            records.Cast<object>().All(r => r is SObject { ApiName: "AggregateResult" }))
            return (T)(object)(List<AggregateResult>)new QueryRows(records.Cast<SObject>());
        if (view.Group == null && value is T same) return same;

        switch (Classify(root, target))
        {
            case Fit.Up: return (T)Link(root, target, true);
            case Fit.Down: return (T)Link(root, target, true);
            case Fit.Loose:
                if (view.Group != null && view.Group.Strict) break;
                return (T)Copy(view, target);
        }

        throw new TypeException($"Invalid conversion from runtime type {Name(root.CollectionType)} to {Name(target)}");
    }

    public static bool Is<T>(object value) where T : class
    {
        if (value == null) return false;
        if (value is not IApexView && IterableOrigin.Of(value) is var origin && !ReferenceEquals(origin, value)) return Is<T>(origin);
        if (value is not IApexView view) return value is T || Wide8BCompat.IsRecordView<T>(value);
        var root = RootOf(view);
        var target = typeof(T);
        if (root.CollectionType == target) return true;
        CheckIds(root, target);
        if (Definition(target) == typeof(List<>) && root.KeyType == null && Bare(root.ElementType) == typeof(Date) && Bare(target.GetGenericArguments()[0]) == typeof(Datetime)) return true;
        if (target == typeof(List<SObject>) && root.CollectionType == typeof(List<AggregateResult>)) return true;
        var fit = Classify(root, target);
        if (fit == Fit.Loose) return view.Group == null && (value is T || (root.KeyType == null && root.ElementType == typeof(SObject) && IsRecord(target.GetGenericArguments()[^1]) && Definition(target) == typeof(List<>)));
        return fit != Fit.None;
    }

    private enum Fit { None, Up, Down, Loose }

    private static Fit ClassifyLoose(IApexView root, ClrType target)
    {
        var source = root.CollectionType;
        if (Definition(source) != Definition(target)) return Fit.None;
        if (CanUpcast(source, target)) return Fit.Up;
        var from = source.GetGenericArguments();
        var to = target.GetGenericArguments();
        var element = from[^1];
        var wanted = to[^1];
        if (from.Length == 2 && from[0] != to[0]) return KeysCompatible(from[0], to[0]) ? Fit.Loose : Fit.None;
        if (element == typeof(SObject) && IsRecord(wanted))
        {
            if (from.Length == 1) return Fit.Down;
            // Trigger maps and other runtime-built maps are erased to SObject.
            return Fit.Loose;
        }

        if (IsCollection(element) && IsCollection(wanted) && Definition(element) == Definition(wanted))
        {
            var inner = element.GetGenericArguments()[^1];
            if (inner == typeof(SObject) && IsRecord(wanted.GetGenericArguments()[^1])) return Fit.Down;
            if (inner == typeof(object) && root.Group is { Strict: true }) return Fit.None;
            return Fits(root, wanted) ? Fit.Loose : Fit.None;
        }

        // The runtime hands back some collections erased to Object or with another numeric width.
        if (element == typeof(object) && root.Group is { Strict: true }) return Fit.None;
        if (Bare(element) == Bare(wanted)) return Fit.Up;
        if (element == typeof(object)) return Fits(root, wanted) ? Fit.Loose : Fit.None;
        if (IsNumber(element) && IsNumber(wanted)) return Fit.Loose;
        return Fit.None;
    }

    private static bool Fits(IApexView root, ClrType wanted)
    {
        foreach (var item in root.Items())
            if (!TryConvert(item, wanted, false, out _)) return false;
        return true;
    }

    private static bool KeysCompatible(ClrType a, ClrType b) =>
        a == b || Bare(a) == Bare(b) || (IsText(a) && IsText(b)) || (IsNumber(a) && IsNumber(b)) || a == typeof(object) || b == typeof(object);

    internal static IApexView Link(IApexView any, ClrType target, bool strict)
    {
        var group = any.Group;
        if (group == null)
        {
            group = new ApexViewGroup { Root = any, Strict = strict };
            group.Views.Add(any);
            any.Group = group;
        }

        var found = group.Find(target);
        if (found != null) return found;
        var view = (IApexView)(group.Root is IKeyComparerSource { IgnoresCase: true } && target.GetGenericArguments()[0] == typeof(string)
            ? Activator.CreateInstance(target, ProjectNamespace.Comparer) : Activator.CreateInstance(target));
        view.CopyFrom(group.Root);
        view.Group = group;
        group.Views.Add(view);
        return view;
    }

    private static object Copy(IApexView source, ClrType target)
    {
        var args = target.GetGenericArguments();
        if (source is QueryRows rows && target == typeof(List<AggregateResult>)) return (List<AggregateResult>)rows;
        if (source is IDictionary dict && args.Length == 2)
        {
            var map = (IDictionary)Activator.CreateInstance(target);
            foreach (DictionaryEntry e in dict) map[Loose(e.Key, args[0])] = Loose(e.Value, args[1]);
            if (source is INullKeyMap { HasNullKey: true } n && map is INullKeyMap target2 && !args[0].IsValueType) target2.NullKeyValue = Loose(n.NullKeyValue, args[1]);
            return map;
        }

        if (source is IList items && args.Length == 1)
        {
            var list = (IList)Activator.CreateInstance(target);
            foreach (var item in items) list.Add(Loose(item, args[0]));
            return list;
        }

        throw new TypeException($"Invalid conversion from runtime type {Name(source.CollectionType)} to {Name(target)}");
    }

    private static object Loose(object item, ClrType type)
    {
        if (TryConvert(item, type, false, out var result)) return result;
        if (item is SObject && IsRecord(type)) return null;
        throw new TypeException($"Invalid conversion from runtime type {RuntimeName(item)} to {Name(type)}");
    }

    internal static T Mirror<T>(object item)
    {
        if (item is ApexValue && typeof(T) == typeof(object)) return (T)ApexBoxing.Unbox(item);
        if (item is T same) return same;
        if (item == null) return default;
        return TryConvert(item, typeof(T), false, out var result) && result != null ? (T)result : default;
    }

    private static ClrType Definition(ClrType t) => t.IsGenericType ? t.GetGenericTypeDefinition() : null;
    private static bool IsCollection(ClrType t) => Definition(t) is { } d && (d == typeof(List<>) || d == typeof(Map<,>));
    private static bool IsRecord(ClrType t) => t != typeof(SObject) && typeof(SObject).IsAssignableFrom(t);
    private static ClrType Bare(ClrType t) => ApexBoxing.Underlying(t) ?? Nullable.GetUnderlyingType(t) ?? t;
    private static bool IsText(ClrType t) => t == typeof(string) || t == typeof(ID);
    private static int Rank(ClrType t)
    {
        t = Bare(t);
        if (t == typeof(int) || t == typeof(short) || t == typeof(byte)) return 1;
        if (t == typeof(long)) return 2;
        if (t == typeof(double) || t == typeof(float)) return 3;
        if (t == typeof(decimal)) return 4;
        return 0;
    }
    private static bool IsNumber(ClrType t) => Rank(t) > 0;

    internal static bool CanUpcast(ClrType source, ClrType target)
    {
        if (source == target) return true;
        return Upcasts.GetOrAdd((source, target), k =>
        {
            var (s, t) = k;
            if (Definition(s) != Definition(t)) return false;
            var a = s.GetGenericArguments();
            var b = t.GetGenericArguments();
            if (a.Length == 2 && Bare(a[0]) != Bare(b[0])) return false;
            return Widens(a[^1], b[^1]);
        });
    }

    internal static bool Assignable(ClrType from, ClrType to)
    {
        var a = Bare(from);
        var b = Bare(to);
        if (a == b || b == typeof(object)) return true;
        if (IsNumber(a) && IsNumber(b)) return Widens(a, b);
        if (IsText(a) && IsText(b)) return true;
        if (a == typeof(Date) && b == typeof(Datetime)) return true;
        return IsCollection(from) && IsCollection(to) && CanUpcast(from, to);
    }

    private static bool Widens(ClrType from, ClrType to)
    {
        if (from == to || to == typeof(object)) return true;
        if (to.IsAssignableFrom(from)) return true;
        if (Bare(from) == Bare(to)) return true;
        if (IsText(from) && IsText(to)) return true;
        if (from == typeof(Date) && to == typeof(Datetime)) return true;
        if (IsNumber(from) && IsNumber(to)) return Rank(from) <= Rank(to) || (Rank(from) >= 3 && Rank(to) >= 3);
        if (IsCollection(from) && IsCollection(to)) return CanUpcast(from, to);
        return false;
    }

    internal static bool TryConvert(object value, ClrType target, bool strict, out object result)
    {
        value = ApexBoxing.Unbox(value);
        if (ApexBoxing.Underlying(target) is not { } raw) return TryConvertPlain(value, target, strict, out result);
        if (!TryConvertPlain(value, raw, strict, out result)) return false;
        result = ApexBoxing.Wrap(result, target);
        return true;
    }

    private static bool TryConvertPlain(object value, ClrType target, bool strict, out object result)
    {
        var type = Bare(target);
        result = value;
        if (value == null)
        {
            if (target.IsValueType && type == target) result = Activator.CreateInstance(target);
            return true;
        }

        if (type.IsInstanceOfType(value)) return true;
        var source = value.GetType();
        if (IsNumber(source) && IsNumber(type))
        {
            if (strict && !Widens(source, type)) return false;
            if (value is double real && type == typeof(decimal) && global::System.Math.Abs(real) < 7.9e28) { result = DoubleDecimal.From(real); return true; }
            try { result = global::System.Convert.ChangeType(value, type, global::System.Globalization.CultureInfo.InvariantCulture); return true; }
            catch (OverflowException) { return false; }
        }

        if (type == typeof(AggregateResult) && value is SObject { ApiName: "AggregateResult" } agg) { result = AggregateResult.From(agg); return true; }
        if (type == typeof(string) && value is ID id) { result = id.ToString(); return true; }
        if (type == typeof(ID) && value is string text)
        {
            try { result = ID.valueOf(text); return true; }
            catch (global::System.Exception) { return false; }
        }

        if (type == typeof(Datetime) && value is Date day) { result = day.toDatetime(); return true; }
        if (!strict && type == typeof(Date) && value is Datetime stamp) { result = stamp.date(); return true; }
        if (value is IApexView view && IsCollection(type) && Definition(view.CollectionType) == Definition(type))
        {
            var root = RootOf(view);
            if (root.CollectionType == type) { result = root; return true; }
            var fit = Classify(root, type);
            if (fit is Fit.Up or Fit.Down) { result = Link(root, type, true); return true; }
            if (!strict && fit == Fit.Loose) { result = Copy(view, type); return true; }
        }

        return false;
    }

    internal static string RuntimeName(object value) =>
        value == null ? "null" : value is IApexView view ? Name(RootOf(view).CollectionType) : value is SObject r ? r.ApiName : Name(value.GetType());

    internal static string Name(ClrType t)
    {
        t = Bare(t);
        if (t == typeof(object)) return "ANY";
        if (t == typeof(string)) return "String";
        if (t == typeof(int)) return "Integer";
        if (t == typeof(long)) return "Long";
        if (t == typeof(double)) return "Double";
        if (t == typeof(decimal)) return "Decimal";
        if (t == typeof(bool)) return "Boolean";
        if (t == typeof(ID)) return "Id";
        if (t.IsGenericType) return t.Name[..t.Name.IndexOf('`')] + "<" + string.Join(",", t.GetGenericArguments().Select(Name)) + ">";
        return ApexExceptions.QualifiedName(t);
    }

    // ---------- sorting ----------

    private static readonly ConcurrentDictionary<ClrType, bool> Indirect = new();

    internal static void CheckSortable<T>(List<T> list)
    {
        list.Mutable();
        if (list.Count < 2) return;
        var type = Bare(typeof(T));
        if (type.IsValueType || type == typeof(string)) return;
        foreach (var item in list)
        {
            if (item == null) continue;
            object o = item;
            if (o is IApexCollection) throw new ListException(Wide11ACompat.NotComparable);
            if (o is Comparable)
            {
                if (!Indirect.GetOrAdd(o.GetType(), c => c.IsDefined(typeof(ApexIndirectComparableAttribute), true))) continue;
            }
            else
            {
                var c = o.GetType();
                if (o is IComparable || o is SObject || o is IApexCollection || c.Assembly == typeof(ApexCovariance).Assembly || c.Assembly == typeof(object).Assembly) continue;
            }

            throw new ListException("One or more of the items in this list is not Comparable.");
        }
    }

    // ---------- iteration ----------

    public static IEnumerator<T> GetEnumerator<T>(this Iterable<T> source)
    {
        if (source is IEnumerable<T> plain) return plain.GetEnumerator();
        return Walk(source.iterator());
    }

    private static IEnumerator<T> Walk<T>(Iterator<T> it)
    {
        while (it.hasNext()) yield return it.next();
    }

    public static IEnumerable Enumerate(object source)
    {
        if (source is IEnumerable plain) return plain;
        var iface = source?.GetType().GetInterfaces().FirstOrDefault(i => Definition(i) == typeof(Iterable<>));
        if (iface == null) return null;
        return (IEnumerable)typeof(ApexCovariance).GetMethod(nameof(All), global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.Static)
            .MakeGenericMethod(iface.GetGenericArguments()).Invoke(null, new[] { source });
    }

    private static IEnumerable<T> All<T>(Iterable<T> source)
    {
        var it = source.iterator();
        while (it.hasNext()) yield return it.next();
    }
}
