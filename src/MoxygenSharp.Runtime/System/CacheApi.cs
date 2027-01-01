namespace Apex.System;

public static class Cache
{
    public static OrgPartition Org { get; } = new();
    public static SessionPartition Session { get; } = new();

    public enum Visibility { NAMESPACE, ALL }
    public interface CacheBuilder { object doLoad(string key); }

    public class CacheException : Exception
    {
        public CacheException() { }
        public CacheException(string message) : base(message) { }
    }

    public class InvalidCacheKeyException : CacheException
    {
        public InvalidCacheKeyException() { }
        public InvalidCacheKeyException(string message) : base(message) { }
    }

    public class OrgCacheException : CacheException
    {
        public OrgCacheException() { }
        public OrgCacheException(string message) : base(message) { }
    }

    public class SessionCacheException : CacheException
    {
        public SessionCacheException() { }
        public SessionCacheException(string message) : base(message) { }
    }

    public class OrgPartition : Partition
    {
        private readonly Dictionary<string, OrgPartition> named = new(StringComparer.OrdinalIgnoreCase);
        public OrgPartition() : base("default") { }
        private OrgPartition(string name) : base(name) { }
        public OrgPartition getPartition(string partitionName)
        {
            var key = Normalize(partitionName);
            return named.TryGetValue(key, out var p) ? p : named[key] = new OrgPartition(key);
        }
    }

    public class SessionPartition : Partition
    {
        private readonly Dictionary<string, SessionPartition> named = new(StringComparer.OrdinalIgnoreCase);
        public SessionPartition() : base("default") { }
        private SessionPartition(string name) : base(name) { }
        public SessionPartition getPartition(string partitionName)
        {
            var key = Normalize(partitionName);
            return named.TryGetValue(key, out var p) ? p : named[key] = new SessionPartition(key);
        }
    }

    public class Partition
    {
        public const int MAX_KEY_SIZE = 50;
        public const int DEFAULT_TTL_SECS = 86400;
        private readonly string name;
        private readonly Dictionary<string, (object Value, DateTime? Expires, bool Immutable)> values = new();

        internal Partition(string name) { this.name = name; }

        internal static string Normalize(string partitionName)
        {
            if (string.IsNullOrWhiteSpace(partitionName)) throw new InvalidCacheKeyException("Invalid partition name");
            return partitionName.Contains('.') ? partitionName : "local." + partitionName;
        }

        private static string Key(Type builder, string key) => builder.getName().Replace(".", "") + "_" + key;

        private bool Live(string key)
        {
            if (key == null || !values.TryGetValue(key, out var entry)) return false;
            if (entry.Expires == null || entry.Expires > DateTime.UtcNow) return true;
            values.Remove(key);
            return false;
        }

        public void put(string key, object value) => Store(key, value, null, false);
        public void put(string key, object value, int ttlSecs) => Store(key, value, ttlSecs, false);
        public void put(string key, object value, Visibility visibility) => Store(key, value, null, false);
        public void put(string key, object value, int ttlSecs, Visibility visibility, bool immutable) => Store(key, value, ttlSecs, immutable);

        private void Store(string key, object value, int? ttl, bool immutable)
        {
            if (key == null) throw new InvalidCacheKeyException("Invalid Key, Key cannot be null or empty");
            if (Live(key) && values[key].Immutable) return;
            values[key] = (value, ttl == null ? null : DateTime.UtcNow.AddSeconds(ttl.Value), immutable);
        }

        public object get(string key) => Live(key) ? values[key].Value : null;

        public object get(Type cacheBuilder, string key)
        {
            var slot = Key(cacheBuilder, key);
            if (Live(slot)) return values[slot].Value;
            var loaded = ((CacheBuilder)cacheBuilder.newInstance()).doLoad(key);
            Store(slot, loaded, null, false);
            return loaded;
        }

        public Map<string, object> get(IEnumerable<string> keys)
        {
            var map = new Map<string, object>();
            foreach (var key in keys) map.put(key, get(key));
            return map;
        }

        public bool contains(string key) => Live(key);
        public bool contains(Type cacheBuilder, string key) => Live(Key(cacheBuilder, key));

        public Map<string, bool> contains(IEnumerable<string> keys)
        {
            var map = new Map<string, bool>();
            foreach (var key in keys) map.put(key, contains(key));
            return map;
        }

        public bool remove(string key) => Live(key) && values.Remove(key);
        public bool remove(Type cacheBuilder, string key) => remove(Key(cacheBuilder, key));

        public Set<string> getKeys() => new(values.Keys.ToArray().Where(Live));
        public long getNumKeys() => getKeys().Count;
        public string getName() => name;
        public bool isAvailable() => true;
        public decimal getCapacity() => 0m;
        public long getMaxSizeInKB() => 5120;
        public decimal getMissRate() => 0m;
        public long getAvgGetTime() => 0;
        public long getMaxGetTime() => 0;
        public long getAvgValueSize() => 0;
        public long getMaxValueSize() => 0;
    }
}
