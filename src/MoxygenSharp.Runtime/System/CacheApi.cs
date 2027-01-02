namespace Apex.System;

public static partial class Cache
{
    public static OrgPartition Org { get; } = new();
    public static SessionPartition Session { get; } = new();

    public static void Reset() { Org.Clear(); Session.Clear(); }

    private const string NoDefault = "A default partition was not found. To cache without partition reference, designate a partition as default.";

    // Declares a partition from metadata. A default partition serves keys without a partition prefix.
    public static void RegisterPartition(string partitionName, bool isDefault)
    {
        Org.Declare(partitionName, isDefault);
        Session.Declare(partitionName, isDefault);
    }

    public enum Visibility { ALL, NAMESPACE }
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

    public class InvalidParamException : CacheException
    {
        public InvalidParamException() { }
        public InvalidParamException(string message) : base(message) { }
    }

    public class InvalidCacheBuilderException : CacheException
    {
        public InvalidCacheBuilderException() { }
        public InvalidCacheBuilderException(string message) : base(message) { }
    }

    public class ItemSizeLimitExceededException : CacheException
    {
        public ItemSizeLimitExceededException() { }
        public ItemSizeLimitExceededException(string message) : base(message) { }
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
        public int MAX_TTL_SECS => 172800;
        private readonly Dictionary<string, OrgPartition> named = new(StringComparer.OrdinalIgnoreCase);
        private OrgPartition fallback;
        public OrgPartition() : base("default") { IsRoot = true; }
        private OrgPartition(string name) : base(name) { }
        internal override void Clear() { base.Clear(); foreach (var p in named.Values) p.Clear(); }
        internal void Declare(string partitionName, bool isDefault)
        {
            var p = named[partitionName] = new OrgPartition(partitionName);
            if (isDefault) fallback = p;
        }

        private protected override CacheException Error(string message) => new OrgCacheException(message);
        private protected override Partition Fallback => fallback;
        private protected override Partition Named(string partitionName) => named.TryGetValue(partitionName, out var p) ? p : null;

        public OrgPartition getPartition(string partitionName)
        {
            var key = PartitionName(partitionName);
            return named.TryGetValue(key, out var p) ? p : throw NoSuchPartition(key);
        }
    }

    public class SessionPartition : Partition
    {
        public int MAX_TTL_SECS => 28800;
        private readonly Dictionary<string, SessionPartition> named = new(StringComparer.OrdinalIgnoreCase);
        private SessionPartition fallback;
        public SessionPartition() : base("default") { IsRoot = true; }
        private SessionPartition(string name) : base(name) { }
        internal override void Clear() { base.Clear(); foreach (var p in named.Values) p.Clear(); }
        internal void Declare(string partitionName, bool isDefault)
        {
            var p = named[partitionName] = new SessionPartition(partitionName);
            if (isDefault) fallback = p;
        }

        private protected override CacheException Error(string message) => new SessionCacheException(message);
        private protected override Partition Fallback => fallback;
        private protected override Partition Named(string partitionName) => named.TryGetValue(partitionName, out var p) ? p : null;

        public SessionPartition getPartition(string partitionName)
        {
            var key = PartitionName(partitionName);
            return named.TryGetValue(key, out var p) ? p : throw NoSuchPartition(key);
        }
    }

    public partial class Partition
    {
        public const int MAX_KEY_SIZE = 50;
        public const int DEFAULT_TTL_SECS = 86400;
        private readonly string name;
        private readonly Dictionary<string, (object Value, DateTime? Expires, bool Immutable)> values = new();

        internal Partition(string name) { this.name = name; }

        internal virtual void Clear() => values.Clear();
        private protected bool IsRoot;
        private protected virtual CacheException Error(string message) => new CacheException(message);
        private protected virtual Partition Fallback => null;
        private protected virtual Partition Named(string partitionName) => null;

        private Partition Default() => !IsRoot ? this : Fallback ?? throw Error(NoDefault);

        // Cache.Org and Cache.Session route "namespace.partition.key" to that partition.
        private Partition Route(ref string key)
        {
            if (!IsRoot) return this;
            var parts = key?.Split('.');
            if (parts is { Length: 3 })
            {
                var owner = parts[0] + "." + parts[1];
                key = parts[2];
                return Named(owner) ?? throw NoSuchPartition(owner);
            }

            return Default();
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
            CheckKey(key, value);
            var given = key;
            var target = Route(ref key);
            if (target != this) { target.CheckPut(key, ttl, given); target.Store(key, value, ttl, immutable); return; }
            CheckPut(key, ttl);
            if (Disabled) return;
            values[key] = (ApexBoxing.Unbox(value), ttl == null ? null : DateTime.UtcNow.AddSeconds(ttl.Value), immutable);
        }

        public object get(string key) { var t = Lookup(ref key); return t.Live(key) ? t.values[key].Value : null; }

        public object get(Type cacheBuilder, string key)
        {
            CheckBuilder(cacheBuilder);
            var target = Route(ref key);
            if (target != this) return target.get(cacheBuilder, key);
            var slot = Key(cacheBuilder, key);
            if (Live(slot)) return values[slot].Value;
            var loaded = ApexBoxing.Unbox((cacheBuilder.newInstance() as CacheBuilder ?? throw new InvalidCacheBuilderException(cacheBuilder.getName() + " does not implement CacheBuilder")).doLoad(key));
            if (!Disabled) values[slot] = (loaded, null, false);
            return loaded;
        }

        public Map<string, object> get(IEnumerable<string> keys)
        {
            var map = new Map<string, object>();
            if (IsRoot && !keys.Any()) Default();
            foreach (var key in keys) map.put(key, get(key));
            return map;
        }

        public bool contains(string key) => Lookup(ref key).Live(key);
        public bool contains(Type cacheBuilder, string key) => Route(ref key).Live(Key(cacheBuilder, key));

        public Map<string, bool> contains(IEnumerable<string> keys)
        {
            var map = new Map<string, bool>();
            if (IsRoot && !keys.Any()) Default();
            foreach (var key in keys) map.put(key, contains(key));
            return map;
        }

        public bool remove(string key) { var t = Lookup(ref key); return t.Live(key) && t.values.Remove(key); }
        public bool remove(Type cacheBuilder, string key) { CheckBuilder(cacheBuilder); var t = Route(ref key); var slot = Key(cacheBuilder, key); return t.Live(slot) && t.values.Remove(slot); }

        public Set<string> getKeys() { var t = Default(); return new(t.values.Keys.ToArray().Where(t.Live)); }
        public long getNumKeys() => getKeys().Count;
        public string getName() => Default().name;
        public string MxName() => getName();
        public bool isAvailable() => true;
        public decimal getCapacity() { Default(); return 0.0m; }
        public long getMaxSizeInKB() => 5120;
        public decimal getMissRate() { Default(); return 0m; }
        public long getAvgGetTime() => 0;
        public long getMaxGetTime() => 0;
        public long getAvgValueSize() => 0;
        public long getMaxValueSize() => 0;
    }
}
