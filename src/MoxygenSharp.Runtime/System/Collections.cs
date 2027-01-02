namespace Apex.System;

public partial class List<T> : global::System.Collections.Generic.List<T>
{
    public List() { }
    internal bool Untyped;
    public List(int size) : base(new T[Wide13ACompat.ListSize(size)]) { }
    public List(IEnumerable<T> items) : base(items ?? Array.Empty<T>()) { }
    public List(global::System.Collections.Generic.List<T> items) : base(items ?? new global::System.Collections.Generic.List<T>()) { }
    public List(Set<T> items) : base(items ?? Enumerable.Empty<T>()) { }

    public static implicit operator List<T>(List<SObject> source)
    {
        if (source == null)
        {
            return null;
        }

        var result = new List<T> { Frozen = source.Frozen };

        foreach (var row in source)
        {
            if (row is T typed)
            {
                result.Add(typed);
            }
            else if (typeof(T) == typeof(AggregateResult) && row?.ApiName == "AggregateResult")
            {
                result.Add((T)(object)AggregateResult.From(row));
            }
            else if (row is SObject && typeof(SObject).IsAssignableFrom(typeof(T)))
            {
                // Apex lets a List<SObject> query result be cast to List<Account>
                // even when the rows are another SObject type. Keep the row count.
                result.Add(default);
            }
            else
            {
                result.Add((T)(object)row);
            }
        }

        return result;
    }

    public void add(T item) { item = ApexBoxing.UnboxItem(item); Store(item); Add(item); Changed(); Sync(); }
    public void add(int index, T item) { item = ApexBoxing.UnboxItem(item); Store(item); if (index < 0 || index >= Count) throw new ArgumentOutOfRangeException("index", index, "List index out of bounds: " + index); Insert(index, item); Changed(); Sync(); }
    public void addAll(IEnumerable<T> items)
    {
        Mutable();
        if (items != null)
        {
            views?.CheckAll(items);
            items = ApexBoxing.UnboxItems(items);
            var before = Count;
            AddRange(items);
            if (Count != before) Changed();
            Sync();
        }
    }

    public void addAll(List<T> items) => addAll((IEnumerable<T>)items);
    public void addAll(Set<T> items) => addAll((IEnumerable<T>)items);

    public T get(int index) => this[index];
    public T set(int index, T item)
    {
        Mutable();
        var previous = origins != null && (uint)index < (uint)Count ? base[index] : this[index];
        this[index] = ApexBoxing.UnboxItem(item);
        return previous;
    }

    [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)] public int size() => Count;
    [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)] public bool isEmpty() => Count == 0;
    public void clear() { Mutable(); Clear(); Changed(); Sync(); }
    public bool contains(T item) => indexOf(item) >= 0;
    internal bool OpaqueSearch;

    public int indexOf(T item)
    {
        if (OpaqueSearch) return -1;
        if (typeof(T).IsValueType || typeof(T) == typeof(string)) return IndexOf(item);
        for (var i = 0; i < Count; i++)
        {
            if (Wide6ECompat.Same(base[i], item)) return i;
        }

        return -1;
    }
    public T remove(int index)
    {
        Mutable();
        var previous = origins != null && (uint)index < (uint)Count ? base[index] : this[index];
        RemoveAt(index);
        Changed();
        Sync();
        return previous;
    }

    public bool remove(T item) { Mutable(); var removed = Remove(ApexBoxing.UnboxItem(item)); Sync(); return removed; }
    public List<T> clone() => SameShape(new((IEnumerable<T>)this) { Untyped = Untyped });
    public string toString() => ApexText.Format(this);
    public Iterator<T> iterator() => CheckedIterator();
    public T[] asArray() => ToArray();
    public bool equals(object other)
    {
        if ((views != null || other is IApexView { Group: not null }) && Wide23CCompat.Same(this, other) is { } same) return same;
        if (other is not List<T>) return other is IApexCollection && ((IApexCollection)this).ApexEquals(other);
        if (other is not List<T> list || list.Count != Count) return false;
        for (var i = 0; i < Count; i++)
        {
            if (!Wide22CCompat.Same(this[i], list[i])) return false;
        }

        return true;
    }
    internal int StableHash()
    {
        var hash = 1;
        foreach (var item in this)
        {
            hash = unchecked((31 * hash) + ApexHash.Of(item));
        }

        return hash;
    }
    public SObjectType getSObjectType()
    {
        if (views is { Strict: true } && typeof(SObject).IsAssignableFrom(views.Root.ElementType) && views.Root.ElementType != typeof(SObject))
            return SchemaCatalog.GetType(views.Root.ElementType.Name);
        if (Untyped) return null;
        if (Count > 0 && base[0] is SObject row)
        {
            return row.getSObjectType();
        }

        if (this is QueryRows { QueriedType: { } queried } && SchemaCatalog.Contains(queried)) return SchemaCatalog.GetType(queried);

        if (typeof(T) == typeof(SObject)) return null;
        if (typeof(SObject).IsAssignableFrom(typeof(T)))
        {
            return SchemaCatalog.GetType(typeof(T).Name);
        }

        throw new TypeException("List does not contain SObjects");
    }

    public static implicit operator List<SObject>(List<T> source)
    {
        if (source == null)
        {
            return null;
        }

        var result = new List<SObject> { Converted = true };
        foreach (var item in source)
        {
            result.add(item is AggregateResult aggregate ? (SObject)aggregate : item as SObject);
        }

        return result;
    }
}

public static class GenericRows
{
    public static string Text(object value) => value is ID id ? id.ToString() : (string)value;
    public static ApexInteger Int(object value) => ApexBoxing.Unbox(value) is { } v ? Wide19CCompat.AssignedInteger(v) : null;
    public static ApexInteger Int(string value) => Wide19CCompat.AssignedInteger(value);
    public static List<SObject> Of(List<SObject> rows) { rows.Untyped = true; return rows; }
}

public class QueryList<T> : List<T>
{
    public QueryList() { }
    internal bool Strict;
    public QueryList(IEnumerable<T> items) : base(items) { }

    public static implicit operator T(QueryList<T> source)
    {
        if (source != null && source.Strict && source.Count != 1)
        {
            throw new QueryException(source.Count == 0 ? "List has no rows for assignment to SObject" : "List has more than 1 row for assignment to SObject");
        }

        if (source == null || source.Count == 0)
        {
            return default;
        }

        return source[0];
    }
}

public partial class Set<T> : global::System.Collections.Generic.HashSet<T>
{
    public Set() : base(ApexValues.ComparerFor<T>(null)) { }
    public Set(IEnumerable<T> items) : base(Wide6DCompat.SetSource(items), ApexValues.ComparerFor<T>(null)) { }
    public Set(List<T> items) : base(Wide6DCompat.SetSource(items), ApexValues.ComparerFor<T>(null)) { }

    public bool add(T item) => AddItem(ApexBoxing.UnboxItem(item));
    public bool addAll(IEnumerable<T> items)
    {
        var changed = false;
        if (items == null)
        {
            return false;
        }

        foreach (var item in items)
        {
            changed |= AddItem(ApexBoxing.UnboxItem(item));
        }

        return changed;
    }

    public bool addAll(List<T> items) => addAll((IEnumerable<T>)items);
    public bool addAll(Set<T> items) => addAll((IEnumerable<T>)items);
    public bool contains(T item) => Contains(ApexBoxing.UnboxItem(item));
    public bool containsAll(IEnumerable<T> items) => items != null && items.All(item => Contains(ApexBoxing.UnboxItem(item)));
    public bool remove(T item) => RemoveItem(ApexBoxing.UnboxItem(item));
    public int size() => Count;
    public bool isEmpty() => Count == 0;
    public void clear() => ClearItems();
    public Set<T> clone() => new(this);
    public List<T> asList() => new(this);
    public string toString() => ApexText.Format(this);
    public bool removeAll(IEnumerable<T> items)
    {
        var changed = false;
        if (items == null) return false;
        if (Owner != null) items = items.ToArray();
        foreach (var item in items)
        {
            changed |= RemoveItem(ApexBoxing.UnboxItem(item));
        }

        return changed;
    }
    public bool removeAll(List<T> items) => removeAll((IEnumerable<T>)items);
    public bool removeAll(Set<T> items) => removeAll((IEnumerable<T>)items);
    public bool retainAll(IEnumerable<T> items)
    {
        if (items == null) return false;
        items = ApexBoxing.UnboxItems(items);
        var keep = items as global::System.Collections.Generic.ISet<T> ?? new global::System.Collections.Generic.HashSet<T>(items, Comparer);
        var remove = this.Where(item => !keep.Contains(item)).ToList();
        foreach (var item in remove) RemoveItem(item);
        return remove.Count > 0;
    }
    public bool retainAll(List<T> items) => retainAll((IEnumerable<T>)items);
    public bool retainAll(Set<T> items) => retainAll((IEnumerable<T>)items);
    public bool equals(object other)
    {
        if (other is not Set<T>) return other is IApexCollection && ((IApexCollection)this).ApexEquals(other);
        if (other is not Set<T> set || set.Count != Count) return false;
        return this.All(set.Contains);
    }
    internal int StableHash()
    {
        var hash = 0;
        foreach (var item in this) hash = unchecked(hash + ApexHash.Of(item));
        return hash;
    }
}

public partial class Map<TKey, TValue> : Dictionary<TKey, TValue>
{
    public Map() : base(CreateComparer()) {}
    internal bool TypedValues;
    public Map(IDictionary<TKey, TValue> items) : base(items ?? new Dictionary<TKey, TValue>(), CreateComparer()) { AdoptNullKey(items); }
    public Map(Map<TKey, TValue> items) : base(items ?? new Map<TKey, TValue>(), CreateComparer()) { AdoptNullKey(items); }
    public Map(IEqualityComparer<TKey> comparer) : base(comparer) { }
    public Map(global::System.Collections.IEnumerable records) : this()
    {
        if (records == null)
        {
            return;
        }

        var index = -1;
        foreach (var item in records)
        {
            index++;
            if (item == null && records is List<TValue> { } held && held.Hidden(index) is { Id: null }) throw new ListException("Row with null Id at index: " + index);
            // A grouped query can alias any field as Id.
            if (item is AggregateResult or Apex.SObjects.AggregateResultSObject)
            {
                SObject row = item as SObject ?? (SObject)(AggregateResult)item;
                var key = ApexBoxing.Unbox(item is AggregateResult agg ? agg.Find("Id") : row.get("Id"));
                if (key == null) continue;
                object k = typeof(TKey) == typeof(string) ? key.ToString() : typeof(TKey) == typeof(ID) ? key as ID ?? ID.valueOf(key.ToString()) : key;
                this[(TKey)k] = (TValue)(item is TValue ? item : row);
                continue;
            }
            if (item is SObject record && record.Id != null)
            {
                this[typeof(TKey) == typeof(string) ? (TKey)(object)record.Id?.ToString() : (TKey)(object)record.Id] = (TValue)(object)record;
            }
            else if (item is SObject) throw new ListException("Row with null Id at index: " + index);
        }
    }

    public static Map<string, TVal> caseInsensitive<TVal>() => new(StringComparer.OrdinalIgnoreCase);

    private static IEqualityComparer<TKey> CreateComparer()
    {
        if (typeof(TKey) == typeof(string))
        {
            return (IEqualityComparer<TKey>)(object)StringComparer.Ordinal;
        }

        return ApexValues.ComparerFor(EqualityComparer<TKey>.Default);
    }

    public TValue put(TKey key, TValue value)
    {
        Mutable();
        key = ApexBoxing.UnboxItem(key);
        value = ApexBoxing.UnboxItem(value);
        TryGetValue(key, out var previous);
        this[key] = value;
        return previous;
    }

    public void putAll(Map<TKey, TValue> other)
    {
        Mutable();
        if (other == null)
        {
            return;
        }

        foreach (var pair in other.Entries())
        {
            var value = ApexBoxing.UnboxItem(pair.Value);
            Store(value);
            RawPut(ApexBoxing.UnboxItem(pair.Key), value);
        }

        Sync();
    }

    public void putAll<T>(List<T> records) where T : SObject
    {
        Mutable();
        foreach (var record in records)
        {
            this[typeof(TKey) == typeof(string) ? (TKey)(object)record.Id?.ToString() : (TKey)(object)record.Id] = (TValue)(object)record;
        }
    }

    public TValue get(TKey key) => TryGetValue(ApexBoxing.UnboxItem(key), out var value) || Resolves(key) && TryGetValue(key, out value) ? value : default;
    public bool containsKey(TKey key) => ContainsKey(ApexBoxing.UnboxItem(key)) || Resolves(key);
    public bool containsValue(TValue value) => typeof(TValue) == typeof(object) ? AllValues.Any(item => Wide22CCompat.Same(item, value)) : AllValues.Contains(value);
    public TValue remove(TKey key)
    {
        Mutable();
        key = ApexBoxing.UnboxItem(key);
        TryGetValue(key, out var previous);
        Remove(key);
        Sync();
        return previous;
    }

    public Set<TKey> keySet() => new(AllKeys);
    public List<TValue> values() => views is { Strict: true } && views.Root.ElementType != typeof(TValue) ? ApexCovariance.Values<TValue>(views.Root) : new(AllValues) { Untyped = typeof(TValue) == typeof(SObject) && !TypedValues, Declared = Declared };
    public int size() => Count;
    public bool isEmpty() => Count == 0;
    public void clear() { Mutable(); Clear(); Sync(); }
    public Map<TKey, TValue> clone() => SameShape(new(this));
    public string toString() => ApexText.Format(this);
    public bool equals(object other)
    {
        if (other is not Map<TKey, TValue> && other is IApexCollection) return ((IApexCollection)this).ApexEquals(other);
        if (other is not Map<TKey, TValue> map || map.Count != Count) return false;
        foreach (var pair in Entries())
        {
            if (!map.TryGetValue(pair.Key, out var value) || !Wide22CCompat.Same(pair.Value, value))
            {
                return false;
            }
        }

        return true;
    }
    internal int StableHash()
    {
        var hash = 0;
        foreach (var pair in Entries())
        {
            hash = unchecked(hash + (ApexHash.Of(pair.Key) ^ ApexHash.Of(pair.Value)));
        }

        return hash;
    }
}

internal static class ApexHash
{
    public static int Of(object value)
    {
        if (value == null) return 0;
        value = ApexBoxing.Unbox(value);
        if (value is string text) return Apex.ApexSharp.Extensions.StringExtensions.hashCode(text);
        if (value is int i) return i;
        if (value is long l) return unchecked((int)(l ^ (l >> 32)));
        return ApexValues.Hash(value);
    }
}

public partial class Iterator<T>
{
    private readonly IEnumerator<T> enumerator;
    private bool started;
    private bool hasCurrent;

    protected Iterator() : this(null) { }

    public Iterator(IEnumerable<T> source)
    {
        enumerator = (source ?? Array.Empty<T>()).GetEnumerator();
    }

    public virtual bool hasNext()
    {
        Check?.Invoke();
        if (!started)
        {
            started = true;
            hasCurrent = enumerator.MoveNext();
        }

        return hasCurrent;
    }

    public virtual T next()
    {
        if (!hasNext())
        {
            throw new NoSuchElementException("Iterator has no more elements");
        }

        var current = enumerator.Current;
        hasCurrent = enumerator.MoveNext();
        return current;
    }
}

public interface Iterable<T>
{
    Iterator<T> iterator();
}

public interface Comparable
{
    int compareTo(object other);
}
