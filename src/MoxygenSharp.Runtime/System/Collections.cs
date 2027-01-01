namespace Apex.System;

public partial class List<T> : global::System.Collections.Generic.List<T>
{
    public List() { }
    public List(IEnumerable<T> items) : base(items ?? Array.Empty<T>()) { }
    public List(global::System.Collections.Generic.List<T> items) : base(items ?? new global::System.Collections.Generic.List<T>()) { }
    public List(Set<T> items) : base(items ?? Enumerable.Empty<T>()) { }

    public static implicit operator List<T>(List<SObject> source)
    {
        var result = new List<T>();
        if (source == null)
        {
            return result;
        }

        foreach (var row in source)
        {
            if (row is T typed)
            {
                result.Add(typed);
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

    public void add(T item) => Add(ApexBoxing.UnboxItem(item));
    public void add(int index, T item) => Insert(index, ApexBoxing.UnboxItem(item));
    public void addAll(IEnumerable<T> items)
    {
        if (items != null)
        {
            AddRange(ApexBoxing.UnboxItems(items));
        }
    }

    public void addAll(List<T> items) => addAll((IEnumerable<T>)items);
    public void addAll(Set<T> items) => addAll((IEnumerable<T>)items);

    public T get(int index) => this[index];
    public T set(int index, T item)
    {
        var previous = this[index];
        this[index] = ApexBoxing.UnboxItem(item);
        return previous;
    }

    public int size() => Count;
    public bool isEmpty() => Count == 0;
    public void clear() => Clear();
    public bool contains(T item) => indexOf(item) >= 0;
    public int indexOf(T item)
    {
        if (typeof(T).IsValueType || typeof(T) == typeof(string)) return IndexOf(item);
        for (var i = 0; i < Count; i++)
        {
            if (ApexValues.Same(this[i], item)) return i;
        }

        return -1;
    }
    public T remove(int index)
    {
        var previous = this[index];
        RemoveAt(index);
        return previous;
    }

    public bool remove(T item) => Remove(ApexBoxing.UnboxItem(item));
    public List<T> clone() => new(this);
    public string toString() => "[" + string.Join(", ", this.Select(item => Convert.ToString(item))) + "]";
    public Iterator<T> iterator() => new(this);
    public T[] asArray() => ToArray();
    public bool equals(object other)
    {
        if (other is not List<T> list || list.Count != Count) return false;
        for (var i = 0; i < Count; i++)
        {
            if (!ApexValues.Same(this[i], list[i])) return false;
        }

        return true;
    }
    public int hashCode()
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
        if (Count > 0 && this[0] is SObject row)
        {
            return row.getSObjectType();
        }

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

        var result = new List<SObject>();
        foreach (var item in source)
        {
            result.add(item as SObject);
        }

        return result;
    }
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
    public Set(IEnumerable<T> items) : base(items ?? Array.Empty<T>(), ApexValues.ComparerFor<T>(null)) { }
    public Set(List<T> items) : base(items ?? Enumerable.Empty<T>(), ApexValues.ComparerFor<T>(null)) { }

    public bool add(T item) => Add(ApexBoxing.UnboxItem(item));
    public bool addAll(IEnumerable<T> items)
    {
        var changed = false;
        if (items == null)
        {
            return false;
        }

        foreach (var item in items)
        {
            changed |= Add(ApexBoxing.UnboxItem(item));
        }

        return changed;
    }

    public bool addAll(List<T> items) => addAll((IEnumerable<T>)items);
    public bool addAll(Set<T> items) => addAll((IEnumerable<T>)items);
    public bool contains(T item) => Contains(ApexBoxing.UnboxItem(item));
    public bool containsAll(IEnumerable<T> items) => items != null && items.All(item => Contains(ApexBoxing.UnboxItem(item)));
    public bool remove(T item) => Remove(ApexBoxing.UnboxItem(item));
    public int size() => Count;
    public bool isEmpty() => Count == 0;
    public void clear() => Clear();
    public Set<T> clone() => new(this);
    public List<T> asList() => new(this);
    public string toString() => "{" + string.Join(", ", this.Select(item => Convert.ToString(item))) + "}";
    public bool removeAll(IEnumerable<T> items)
    {
        var changed = false;
        if (items == null) return false;
        foreach (var item in items)
        {
            changed |= Remove(ApexBoxing.UnboxItem(item));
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
        foreach (var item in remove) Remove(item);
        return remove.Count > 0;
    }
    public bool retainAll(List<T> items) => retainAll((IEnumerable<T>)items);
    public bool retainAll(Set<T> items) => retainAll((IEnumerable<T>)items);
    public bool equals(object other)
    {
        if (other is not Set<T> set || set.Count != Count) return false;
        return this.All(set.Contains);
    }
    public int hashCode()
    {
        var hash = 0;
        foreach (var item in this) hash = unchecked(hash + ApexHash.Of(item));
        return hash;
    }
}

public partial class Map<TKey, TValue> : Dictionary<TKey, TValue>
{
    public Map() : base(CreateComparer()) { }
    public Map(IDictionary<TKey, TValue> items) : base(items ?? new Dictionary<TKey, TValue>(), CreateComparer()) { }
    public Map(Map<TKey, TValue> items) : base(items ?? new Map<TKey, TValue>(), CreateComparer()) { }
    public Map(IEqualityComparer<TKey> comparer) : base(comparer) { }
    public Map(global::System.Collections.IEnumerable records) : this()
    {
        if (records == null)
        {
            return;
        }

        foreach (var item in records)
        {
            if (item is SObject record && record.Id != null)
            {
                this[(TKey)(object)record.Id] = (TValue)(object)record;
            }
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
        key = ApexBoxing.UnboxItem(key);
        value = ApexBoxing.UnboxItem(value);
        TryGetValue(key, out var previous);
        this[key] = value;
        return previous;
    }

    public void putAll(Map<TKey, TValue> other)
    {
        if (other == null)
        {
            return;
        }

        foreach (var pair in other)
        {
            this[ApexBoxing.UnboxItem(pair.Key)] = ApexBoxing.UnboxItem(pair.Value);
        }
    }

    public void putAll<T>(List<T> records) where T : SObject
    {
        foreach (var record in records)
        {
            this[(TKey)(object)record.Id] = (TValue)(object)record;
        }
    }

    public TValue get(TKey key) => TryGetValue(ApexBoxing.UnboxItem(key), out var value) ? value : default;
    public bool containsKey(TKey key) => ContainsKey(ApexBoxing.UnboxItem(key));
    public bool containsValue(TValue value) => typeof(TValue) == typeof(object) ? Values.Any(item => ApexValues.Same(item, value)) : Values.Contains(value);
    public TValue remove(TKey key)
    {
        key = ApexBoxing.UnboxItem(key);
        TryGetValue(key, out var previous);
        Remove(key);
        return previous;
    }

    public Set<TKey> keySet() => new(Keys);
    public List<TValue> values() => new(Values);
    public int size() => Count;
    public bool isEmpty() => Count == 0;
    public void clear() => Clear();
    public Map<TKey, TValue> clone() => new(this);
    public string toString() => "{" + string.Join(", ", this.OrderBy(pair => Convert.ToString(pair.Key), StringComparer.Ordinal).Select(pair => pair.Key + "=" + pair.Value)) + "}";
    public bool equals(object other)
    {
        if (other is not Map<TKey, TValue> map || map.Count != Count) return false;
        foreach (var pair in this)
        {
            if (!map.TryGetValue(pair.Key, out var value) || !ApexValues.Same(pair.Value, value))
            {
                return false;
            }
        }

        return true;
    }
    public int hashCode()
    {
        var hash = 0;
        foreach (var pair in this)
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

public class Iterator<T>
{
    private readonly IEnumerator<T> enumerator;
    private bool started;
    private bool hasCurrent;

    public Iterator(IEnumerable<T> source)
    {
        enumerator = (source ?? Array.Empty<T>()).GetEnumerator();
    }

    public bool hasNext()
    {
        if (!started)
        {
            started = true;
            hasCurrent = enumerator.MoveNext();
        }

        return hasCurrent;
    }

    public T next()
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
