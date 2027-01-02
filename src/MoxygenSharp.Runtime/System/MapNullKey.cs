namespace Apex.System;

internal interface INullKeyMap
{
    bool HasNullKey { get; }
    object NullKeyValue { get; set; }
}

// Apex maps accept a null key, which Dictionary rejects, so that entry is kept beside it.
public partial class Map<TKey, TValue> : INullKeyMap, INullKeyEntry
{
    private bool hasNullKey;
    private TValue nullKeyValue;

    bool INullKeyMap.HasNullKey => hasNullKey;
    object INullKeyMap.NullKeyValue { get => nullKeyValue; set => RawPut(default, ApexCovariance.Mirror<TValue>(value)); }

    private void RawPut(TKey key, TValue value)
    {
        if (keyViews != null && !ContainsKey(key)) KeyAdded(key);
        if (key is null) { hasNullKey = true; nullKeyValue = value; }
        else base[key] = value;
    }

    private void AdoptNullKey(object source)
    {
        if (source is INullKeyMap { HasNullKey: true } map) RawPut(default, ApexCovariance.Mirror<TValue>(map.NullKeyValue));
    }

    public new void Add(TKey key, TValue value)
    {
        // Apex map literals keep the last value for a repeated key.
        RawPut(key, value);
    }

    public new bool TryGetValue(TKey key, out TValue value)
    {
        if (key is not null) return base.TryGetValue(key, out value);
        value = nullKeyValue;
        return hasNullKey;
    }

    public new bool ContainsKey(TKey key) => key is null ? hasNullKey : base.ContainsKey(key);

    public new bool Remove(TKey key)
    {
        if (keyViews != null) KeyDropped(key);
        if (key is not null) return base.Remove(key);
        var had = hasNullKey;
        hasNullKey = false;
        nullKeyValue = default;
        return had;
    }

    public new void Clear()
    {
        base.Clear();
        if (keyViews != null) KeysDropped();
        hasNullKey = false;
        nullKeyValue = default;
    }

    public new int Count => base.Count + (hasNullKey ? 1 : 0);

    bool INullKeyEntry.HasNullKey => hasNullKey;
    object INullKeyEntry.NullKeyValue => nullKeyValue;

    private IEnumerable<KeyValuePair<TKey, TValue>> Entries()
    {
        if (!hasNullKey) return this;
        return new[] { new KeyValuePair<TKey, TValue>(default, nullKeyValue) }.Concat(this);
    }

    private IEnumerable<TKey> AllKeys => hasNullKey ? base.Keys.Prepend(default(TKey)) : base.Keys;
    private IEnumerable<TValue> AllValues => hasNullKey ? base.Values.Prepend(nullKeyValue) : base.Values;
}

internal interface INullKeyEntry { bool HasNullKey { get; } object NullKeyValue { get; } }
