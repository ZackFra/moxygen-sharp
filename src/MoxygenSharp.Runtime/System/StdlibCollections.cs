using global::System.Collections.Concurrent;
using global::System.Reflection;

namespace Apex.System;

internal interface IApexCollection
{
    bool ApexEquals(object other);
    int ApexHashCode();
    int hashCode();
}

public partial class List<T> : IApexCollection
{
    public static List<T> Sized(int length)
    {
        if (length < 0) throw new ListException("Invalid initial list size: " + length);
        var list = new List<T> { Capacity = length };
        for (var i = 0; i < length; i++) list.Add(default);
        return list;
    }

    public List<T> deepClone() => deepClone(false, false, false);
    public List<T> deepClone(bool preserveId) => deepClone(preserveId, false, false);
    public List<T> deepClone(bool preserveId, bool preserveReadonlyTimestamps) => deepClone(preserveId, preserveReadonlyTimestamps, false);
    public List<T> deepClone(bool preserveId, bool preserveReadonlyTimestamps, bool preserveAutonumber)
    {
        var copy = new List<T> { Capacity = Count };
        foreach (var item in this) copy.Add(ApexValues.CloneRecord(item, preserveId, preserveReadonlyTimestamps, preserveAutonumber));
        return SameShape(copy);
    }

    public void sort()
    {
        Mutable();
        var sample = default(T);
        var found = false;
        foreach (var item in this)
        {
            if (item != null) { sample = item; found = true; break; }
        }

        if (!found) return;
        if (sample is Comparable)
        {
            StableSort((a, b) => a == null ? (b == null ? 0 : -1) : b == null ? 1 : ((Comparable)a).compareTo(b));
            return;
        }

        if (sample is SObject || sample is ApexValue || sample is Date || sample is Datetime || sample is Time || sample is ID)
        {
            StableSort((a, b) => ApexValues.Compare(a, b));
            return;
        }

        Sort();
        Changed();
        RawSync();
    }

    public void sort(Comparator<T> comparator)
    {
        Mutable();
        if (comparator == null)
        {
            Sort();
            RawSync();
            return;
        }

        Sort((left, right) => comparator.compare(left, right));
        RawSync();
    }

    internal void StableSort(Comparison<T> comparison)
    {
        var sorted = ToArray();
        var buffer = new T[sorted.Length];
        MergeSort(sorted, buffer, 0, sorted.Length, comparison);
        for (var i = 0; i < sorted.Length; i++) RawSet(i, sorted[i]);
        Changed();
        RawSync();
    }

    private static void MergeSort(T[] items, T[] buffer, int start, int end, Comparison<T> comparison)
    {
        if (end - start < 2) return;
        var mid = start + ((end - start) / 2);
        MergeSort(items, buffer, start, mid, comparison);
        MergeSort(items, buffer, mid, end, comparison);
        int left = start, right = mid, at = start;
        while (left < mid && right < end) buffer[at++] = comparison(items[right], items[left]) < 0 ? items[right++] : items[left++];
        while (left < mid) buffer[at++] = items[left++];
        while (right < end) buffer[at++] = items[right++];
        Array.Copy(buffer, start, items, start, end - start);
    }

    bool IApexCollection.ApexEquals(object other)
    {
        if (ReferenceEquals(this, other)) return true;
        if ((views != null || other is IApexView { Group: not null }) && Wide23CCompat.Same(this, other) is { } same) return same;
        if (other is not IApexCollection || other is not IList list || list.Count != Count) return false;
        for (var i = 0; i < Count; i++)
        {
            if (!Wide22CCompat.Same(this[i], list[i])) return false;
        }

        return true;
    }

    int IApexCollection.ApexHashCode() => StableHash();
}

public partial class Set<T> : IApexCollection
{
    public Iterator<T> iterator() => CheckedIterator();

    bool IApexCollection.ApexEquals(object other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is Set<T> set) return set.Count == Count && this.All(set.Contains);
        if (other is not IApexCollection || other is IList || other is IDictionary) return false;
        var rest = ((IEnumerable)other).Cast<object>().ToList();
        return rest.Count == Count && this.All(item => rest.Any(o => Wide22CCompat.Same(item, o)));
    }

    int IApexCollection.ApexHashCode() => StableHash();
}

public partial class Map<TKey, TValue> : IApexCollection
{
    public Map<TKey, TValue> deepClone()
    {
        var copy = new Map<TKey, TValue>(Comparer) { Declared = Declared };
        foreach (var pair in Entries()) copy[pair.Key] = ApexValues.CloneRecord(pair.Value, true, false, false);
        return copy;
    }

    bool IApexCollection.ApexEquals(object other)
    {
        if (ReferenceEquals(this, other)) return true;
        if (other is Map<TKey, TValue> map)
        {
            if (map.Count != Count) return false;
            foreach (var pair in Entries())
            {
                if (!map.TryGetValue(pair.Key, out var value) || !Wide22CCompat.Same(pair.Value, value)) return false;
            }

            return true;
        }

        if (other is not IApexCollection || other is not IDictionary dict || dict.Count != Count) return false;
        foreach (var pair in Entries())
        {
            try
            {
                if (pair.Key is null) { if (other is not INullKeyMap { HasNullKey: true } o || !Wide22CCompat.Same(pair.Value, o.NullKeyValue)) return false; continue; }
                var key = ApexBoxing.Coerce(pair.Key, other.GetType().GetGenericArguments()[0]);
                if (!dict.Contains(key) || !Wide22CCompat.Same(pair.Value, dict[key])) return false;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        return true;
    }

    int IApexCollection.ApexHashCode() => StableHash();
}

public static partial class ApexValues
{
    private sealed class CustomEquality
    {
        public MethodInfo Equals;
        public MethodInfo Hash;
    }

    private static readonly ConcurrentDictionary<global::System.Type, CustomEquality> Customs = new();

    private static CustomEquality Custom(global::System.Type type) => Customs.GetOrAdd(type, Find);

    private static CustomEquality Find(global::System.Type type)
    {
        if (type.IsValueType || type == typeof(string) || type.Assembly == typeof(ApexValues).Assembly || type.Assembly == typeof(object).Assembly) return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        var eq = type.GetMethod("equals", flags, null, new[] { typeof(object) }, null);
        var hash = type.GetMethod("hashCode", flags, null, global::System.Type.EmptyTypes, null);
        if (eq == null || ApexBoxing.Clr(eq.ReturnType) != typeof(bool) || eq.DeclaringType == typeof(object)) return null;
        if (hash != null && ApexBoxing.Clr(hash.ReturnType) != typeof(int)) hash = null;
        return new CustomEquality { Equals = eq, Hash = hash };
    }

    private static object Call(MethodInfo method, object target, params object[] args)
    {
        try
        {
            return ApexBoxing.Unbox(method.Invoke(target, args)) ?? throw ApexBoxing.Npe();
        }
        catch (TargetInvocationException ex) when (ex.InnerException != null)
        {
            global::System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    internal static IEqualityComparer<T> ComparerFor<T>(IEqualityComparer<T> fallback)
    {
        var type = typeof(T);
        if (Wide16ACompat.ComparerFor<T>() is { } exact) return exact;
        if (type.IsValueType || type == typeof(string) || type == typeof(ID)) return fallback;
        if (type == typeof(object)) return new ObjectComparer<T>();
        if (type == typeof(SObject) || typeof(IApexCollection).IsAssignableFrom(type) || Custom(type) != null || type.IsInterface || (type.IsClass && !type.IsSealed && type != typeof(object) && type.Assembly != typeof(ApexValues).Assembly && type.Assembly != typeof(object).Assembly))
        {
            return new ValueComparer<T>();
        }

        return fallback;
    }

    private sealed class ValueComparer<T> : IEqualityComparer<T>
    {
        // Hashed collections keep the identity hash of a class that declares equals without hashCode.
        public bool Equals(T x, T y) => ReferenceEquals(x, y) || (!Unhashed(x) && Same(x, y));
        public int GetHashCode(T obj) => Unhashed(obj) ? obj.GetHashCode() : Hash(obj);
    }

    // Keys of type object match whether they arrive wrapped or plain.
    private sealed class ObjectComparer<T> : IEqualityComparer<T>
    {
        public bool Equals(T x, T y) => x is SObject record ? record.SameRecord(y as SObject) : x is decimal or ApexDecimal ? Wide22CCompat.Same(x, y) : Hashed(x) ? ReferenceEquals(x, y) || Same(x, y) : global::System.Collections.Generic.EqualityComparer<object>.Default.Equals(ApexBoxing.Unbox(x), ApexBoxing.Unbox(y));
        public int GetHashCode(T obj) => obj is SObject || Hashed(obj) ? Hash(obj) : ApexBoxing.Unbox(obj)?.GetHashCode() ?? 0;
    }

    private static bool Unhashed(object value) =>
        value != null && value is not IApexCollection && value is not SObject && value.GetType().Namespace != "Moxygen" && Custom(value.GetType()) is { Hash: null };

    public static bool Same(object left, object right)
    {
        if (ReferenceEquals(left, right)) return true;
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        if (left == null || right == null) return false;
        if (left is IApexCollection collection) return collection.ApexEquals(right);
        if (left is SObject record) return record.SameRecord(right as SObject);
        if (left is string || left.GetType().IsValueType) return left.Equals(right);
        var custom = Custom(left.GetType());
        return custom != null ? Call(custom.Equals, left, right) is true : left.Equals(right);
    }

    public static int Hash(object value)
    {
        if (value == null) return 0;
        value = ApexBoxing.Unbox(value);
        if (value is IApexCollection collection) return collection.ApexHashCode();
        if (value is SObject record) return StringComparer.OrdinalIgnoreCase.GetHashCode(record.ApiName ?? "");
        if (value is string || value.GetType().IsValueType) return value.GetHashCode();
        var custom = Custom(value.GetType());
        if (custom == null) return value.GetHashCode();
        return custom.Hash == null ? 0 : Call(custom.Hash, value) as int? ?? 0;
    }

    private static readonly global::System.Collections.Concurrent.ConcurrentDictionary<global::System.Type, MethodInfo> LoneHashes = new();

    // An explicit hashCode() call reaches a user method even when the class declares no equals().
    internal static int InstanceHash(object value)
    {
        var type = value.GetType();
        if (!type.IsValueType && type != typeof(string) && type.Assembly != typeof(ApexValues).Assembly && type.Assembly != typeof(object).Assembly && Custom(type) == null)
        {
            var hash = LoneHashes.GetOrAdd(type, t =>
            {
                var m = t.GetMethod("hashCode", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase, null, global::System.Type.EmptyTypes, null);
                return m != null && ApexBoxing.Clr(m.ReturnType) == typeof(int) ? m : null;
            });
            if (hash != null) return Call(hash, value) as int? ?? 0;
        }
        return Hash(value);
    }

    internal static int Compare(object left, object right)
    {
        if (left == null) return right == null ? 0 : -1;
        if (right == null) return 1;
        left = ApexBoxing.Unbox(left);
        right = ApexBoxing.Unbox(right);
        return (left, right) switch
        {
            (Comparable c, _) => c.compareTo(right),
            (SObject a, SObject b) => SObject.CompareRecords(a, b),
            (Date a, Date b) => a.CompareTo(b),
            (Datetime a, Datetime b) => a.CompareTo(b),
            (Time a, Time b) => a == b ? 0 : a < b ? -1 : 1,
            (ID a, ID b) => string.CompareOrdinal(a.ToString(), b.ToString()),
            (string a, string b) => string.CompareOrdinal(a, b),
            (double a, double b) when double.IsNaN(a) || double.IsNaN(b) => double.IsNaN(a).CompareTo(double.IsNaN(b)),
            _ => Comparer<object>.Default.Compare(left, right)
        };
    }

    internal static T CloneRecord<T>(T item, bool preserveId, bool preserveTimestamps, bool preserveAutonumber)
    {
        if (item is not SObject record) return item;
        var copy = (SObject)record.clone(preserveId, true, preserveTimestamps, preserveAutonumber);
        if (copy is not T) return item;
        if (!preserveTimestamps)
        {
            foreach (var name in new[] { "CreatedDate", "CreatedById", "LastModifiedDate", "LastModifiedById", "SystemModstamp" })
            {
                if (copy.isSet(name)) copy.put(name, null);
            }
        }

        return (T)(object)copy;
    }
}
