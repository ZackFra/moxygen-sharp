using System.Reflection;
using System.Runtime.CompilerServices;
using ClrType = global::System.Type;
using G = global::System.Collections.Generic;

namespace Apex.System;

internal interface IJobCopyable
{
    object EmptyCopy();
    void FillCopy(object source, Func<object, object> copy);
}

public partial class List<T> : IJobCopyable
{
    object IJobCopyable.EmptyCopy()
    {
        var copy = this is QueryRows rows ? (List<T>)(object)new QueryRows { QueriedType = rows.QueriedType }
            : this is QueryList<T> query ? new QueryList<T> { Strict = query.Strict } : new List<T>();
        copy.Untyped = Untyped;
        copy.Declared = Declared;
        copy.OpaqueSearch = OpaqueSearch;
        return copy;
    }

    void IJobCopyable.FillCopy(object source, Func<object, object> copy)
    {
        var from = (List<T>)source;
        for (var i = 0; i < from.Count; i++) base.Add(JobCopy.Same<T>() ? from[i] : (T)copy(from[i]));
    }
}

public partial class Set<T> : IJobCopyable
{
    object IJobCopyable.EmptyCopy() => new Set<T>();

    void IJobCopyable.FillCopy(object source, Func<object, object> copy)
    {
        foreach (var item in (Set<T>)source) Add(JobCopy.Same<T>() ? item : (T)copy(item));
    }
}

public partial class Map<TKey, TValue> : IJobCopyable
{
    object IJobCopyable.EmptyCopy() => new Map<TKey, TValue>(Comparer) { TypedValues = TypedValues, Declared = Declared };

    void IJobCopyable.FillCopy(object source, Func<object, object> copy)
    {
        var from = (Map<TKey, TValue>)source;
        foreach (var pair in (Dictionary<TKey, TValue>)from)
            RawPut(JobCopy.Same<TKey>() ? pair.Key : (TKey)copy(pair.Key), JobCopy.Same<TValue>() ? pair.Value : (TValue)copy(pair.Value));
        if (from.hasNullKey) RawPut(default, (TValue)copy(from.nullKeyValue));
    }
}

public partial class Wide6BCompat
{
    internal static object CopyView(object view, Func<object, object> copy) => view is BatchView v ? new BatchView(copy(v.Inner)) : null;
}

public partial class ClassStubs
{
    internal static void CopyStub(object from, object to, Func<object, object> copy) =>
        Stubs.Add(to, new State { Provider = (StubProvider)copy(ProviderOf(from)) });
}

// System.enqueueJob and Database.executeBatch serialize the job: it runs on a copy
// of the object graph taken at submission, with transient fields left null.
internal sealed class JobCopy
{
    private const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
    private static readonly Assembly Runtime = typeof(JobCopy).Assembly;
    private static readonly Func<object, object> Shallow = (Func<object, object>)Delegate.CreateDelegate(typeof(Func<object, object>),
        typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic));
    private static readonly ConditionalWeakTable<ClrType, Shape> Shapes = new();

    private sealed class Shape
    {
        public bool Copies;
        public bool Record;
        public (FieldInfo Field, bool Transient)[] Fields;
    }

    private readonly Dictionary<object, object> copies = new(ReferenceEqualityComparer.Instance);
    private readonly G.List<ApexViewGroup> groups = new();
    private readonly Func<object, object> copy;

    private JobCopy() { copy = Copy; }

    internal static T Of<T>(T job) where T : class
    {
        if (job == null) return null;
        var graph = new JobCopy();
        var result = (T)graph.Copy(job);
        for (var i = 0; i < graph.groups.Count; i++) graph.groups[i].Sync(graph.groups[i].Root);
        return result;
    }

    // Restores `target` in place to the state held by `snapshot`.
    internal static void Restore(object target, object snapshot)
    {
        var shape = ShapeOf(target.GetType());
        if (!shape.Copies) return;
        var graph = new JobCopy();
        graph.copies[snapshot] = target;
        graph.Fill(shape, snapshot, target);
        for (var i = 0; i < graph.groups.Count; i++) graph.groups[i].Sync(graph.groups[i].Root);
    }

    internal static void Clear(object instance)
    {
        var type = instance.GetType();
        if (instance is global::System.Exception) return;
        var shape = ShapeOf(type);
        if (!shape.Copies || shape.Record || !UserAssembly(type.BaseType.Assembly) && type.BaseType != typeof(object)) return;
        foreach (var (field, _) in shape.Fields)
            if (!field.FieldType.IsValueType || Nullable.GetUnderlyingType(field.FieldType) != null) field.SetValue(instance, null);
    }

    internal static void DropTransient(object job)
    {
        var shape = ShapeOf(job.GetType());
        if (!shape.Copies) return;
        foreach (var (field, transient) in shape.Fields) if (transient) field.SetValue(job, null);
    }

    internal static bool Same<T>() => Holder<T>.Same;

    private static class Holder<T>
    {
        public static readonly bool Same = Immutable(typeof(T));
    }

    private static bool Immutable(ClrType t) =>
        t.IsValueType || t == typeof(string) || t == typeof(ID) || typeof(ApexValue).IsAssignableFrom(t) || t == typeof(Datetime) || t == typeof(Date);

    private static bool UserAssembly(Assembly a) =>
        a != Runtime && a != typeof(object).Assembly && !a.IsDynamic && ExceptionOrigin.IsUser(a);

    private static Shape ShapeOf(ClrType t) => Shapes.GetValue(t, Build);

    private static Shape Build(ClrType t)
    {
        if (typeof(SObject).IsAssignableFrom(t) || t == typeof(AggregateResult))
        {
            var held = new G.List<(FieldInfo, bool)>();
            for (var c = t; c != typeof(object); c = c.BaseType)
                foreach (var f in c.GetFields(Instance))
                    if (f.FieldType == typeof(HashSet<string>) || f.FieldType == typeof(Dictionary<string, object>) || f.FieldType == typeof(Dictionary<string, SObject>) ||
                        f.FieldType == typeof(Dictionary<string, List<SObject>>) || typeof(IJobCopyable).IsAssignableFrom(f.FieldType) ||
                        c.Assembly != Runtime && !Immutable(f.FieldType))
                        held.Add((f, false));
            return new Shape { Copies = true, Record = true, Fields = held.ToArray() };
        }

        if (!t.IsClass || t.IsArray || typeof(Delegate).IsAssignableFrom(t) || t.Namespace == "Moxygen" || !UserAssembly(t.Assembly)) return new Shape();
        var fields = new G.List<(FieldInfo, bool)>();
        for (var c = t; c != null && UserAssembly(c.Assembly); c = c.BaseType)
        {
            foreach (var f in c.GetFields(Instance))
            {
                var transient = IsTransient(c, f);
                fields.Add((f, transient));
            }
        }
        return new Shape { Copies = true, Fields = fields.ToArray() };
    }

    private static bool Marked(MemberInfo m) => m != null && m.GetCustomAttributesData().Any(a => a.AttributeType.Name is "Transient" or "TransientAttribute");

    private static bool IsTransient(ClrType owner, FieldInfo f)
    {
        if ((f.Attributes & FieldAttributes.NotSerialized) != 0) return true;
        if (f.Name.StartsWith("__backing_", StringComparison.Ordinal)) return Marked(owner.GetProperty(f.Name[10..], Instance));
        if (Marked(f)) return true;
        var end = f.Name.IndexOf('>');
        return f.Name.StartsWith('<') && end > 1 && Marked(owner.GetProperty(f.Name[1..end], Instance));
    }

    private object Copy(object value)
    {
        if (value == null || value is string || value is ApexValue || value is ValueType) return value;
        if (copies.TryGetValue(value, out var done)) return done;

        if (value is IJobCopyable collection)
        {
            if (value is IApexView { Group: { } group })
            {
                var mirrored = new ApexViewGroup { Strict = group.Strict };
                foreach (var view in group.Views)
                {
                    var twin = (IApexView)((IJobCopyable)view).EmptyCopy();
                    twin.Group = mirrored;
                    mirrored.Views.Add(twin);
                    if (ReferenceEquals(view, group.Root)) mirrored.Root = twin;
                    copies[view] = twin;
                }
                groups.Add(mirrored);
                ((IJobCopyable)mirrored.Root).FillCopy(group.Root, copy);
                return copies[value];
            }

            var empty = collection.EmptyCopy();
            copies[value] = empty;
            ((IJobCopyable)empty).FillCopy(value, copy);
            return empty;
        }

        if (Wide6BCompat.CopyView(value, copy) is { } batch) return copies[value] = batch;

        if (ClassStubs.Any && ClassStubs.IsStub(value))
        {
            var stub = Shallow(value);
            copies[value] = stub;
            ClassStubs.CopyStub(value, stub, copy);
            return stub;
        }

        if (value is StubDispatchProxy proxy)
        {
            var twin = (StubDispatchProxy)Shallow(proxy);
            copies[value] = twin;
            twin.Provider = (StubProvider)Copy(proxy.Provider);
            return twin;
        }

        var type = value.GetType();
        if (type.IsArray && type.GetArrayRank() == 1 && UserElement(type.GetElementType()))
        {
            var array = (Array)((Array)value).Clone();
            copies[value] = array;
            for (var i = 0; i < array.Length; i++) array.SetValue(Copy(array.GetValue(i)), i);
            return array;
        }

        var shape = ShapeOf(type);
        if (!shape.Copies) return value;
        var result = Shallow(value);
        copies[value] = result;
        Fill(shape, value, result);
        return result;
    }

    private static bool UserElement(ClrType t) => !t.IsValueType && t != typeof(string) && (t == typeof(object) || typeof(SObject).IsAssignableFrom(t) || UserAssembly(t.Assembly));

    private void Fill(Shape shape, object from, object to)
    {
        foreach (var (field, transient) in shape.Fields)
        {
            if (transient) { field.SetValue(to, null); continue; }
            var held = field.GetValue(from);
            if (held == null) { if (!field.IsInitOnly) field.SetValue(to, null); continue; }
            var next = shape.Record ? Container(held) : Copy(held);
            if (!ReferenceEquals(next, held) || !ReferenceEquals(field.GetValue(to), held)) field.SetValue(to, next);
        }
    }

    private object Container(object held)
    {
        switch (held)
        {
            case HashSet<string> names: return new HashSet<string>(names, names.Comparer);
            case Dictionary<string, object> map:
            {
                var twin = new Dictionary<string, object>(map.Count, map.Comparer);
                foreach (var pair in map) twin[pair.Key] = pair.Value is SObject or IJobCopyable ? Copy(pair.Value) : pair.Value;
                return twin;
            }
            case Dictionary<string, SObject> map:
            {
                var twin = new Dictionary<string, SObject>(map.Count, map.Comparer);
                foreach (var pair in map) twin[pair.Key] = (SObject)Copy(pair.Value);
                return twin;
            }
            case Dictionary<string, List<SObject>> map:
            {
                var twin = new Dictionary<string, List<SObject>>(map.Count, map.Comparer);
                foreach (var pair in map) twin[pair.Key] = (List<SObject>)Copy(pair.Value);
                return twin;
            }
            default: return Copy(held);
        }
    }
}

public static class Wide6DCompat
{
    // JSON.deserialize skips constructors and field initializers.
    internal static void ClearDefaults(object instance)
    {
        if (instance != null) JobCopy.Clear(instance);
    }

    // new Set<T>(null) fails in Apex.
    internal static IEnumerable<T> SetSource<T>(IEnumerable<T> items)
    {
        if (items != null) return typeof(T) == typeof(ID) && items is List<T> ids ? Wide23CCompat.Copied(ids) : items;
        foreach (var frame in new global::System.Diagnostics.StackTrace(1, false).GetFrames())
        {
            var method = frame.GetMethod();
            var owner = method?.DeclaringType;
            if (owner == null) break;
            if (owner.Assembly == typeof(Wide6DCompat).Assembly)
            {
                if (method.IsConstructor && owner.IsGenericType && owner.GetGenericTypeDefinition() == typeof(Set<>)) continue;
                break;
            }
            if (ExceptionOrigin.IsUser(owner.Assembly)) throw new NullPointerException("Attempt to de-reference a null object");
            break;
        }
        return Array.Empty<T>();
    }

    internal static bool IsAssertion(global::System.Exception error)
    {
        for (; error != null; error = error.InnerException) if (error is AssertException) return true;
        return false;
    }

    internal static SObjectType TypeOf(ID id)
    {
        // CaseComment Ids have no Apex type.
        if (id.to15().Length == 0 || id.to15().StartsWith("00a", StringComparison.Ordinal) && !SecurityRuntime.InEngine) throw new SObjectException("Cannot locate Apex Type for ID: " + id);
        return SchemaCatalog.TypeFromId(id);
    }
}
