namespace Apex.System;

// Platform cache validation observed on a live org.
public static partial class Cache
{
    public partial class Partition
    {
        private bool IsSession => this is SessionPartition;
        private string Kind => IsSession ? "Session" : "Org";

        private void CheckKey(string key, object value)
        {
            CheckShape(key);
            if (ApexBoxing.Unbox(value) == null) throw new InvalidParamException("Value cannot be null");
        }

        private void CheckPut(string key, int? ttl, string given = null)
        {
            var prefix = "Failed Cache." + Kind + " operation for key '" + (given ?? key) + "': Invalid key: ";
            if (key.Length > MAX_KEY_SIZE) throw new InvalidParamException(prefix + "max key length is " + MAX_KEY_SIZE);
            if (!key.All(char.IsAsciiLetterOrDigit)) throw new InvalidParamException(prefix + "key must be alphanumeric.");
            if (ttl is not { } secs) return;
            var max = IsSession ? 28800 : 172800;
            var where = "Failed Cache." + Kind + ".put() for key '" + key + "': " + (IsSession ? "Session" : "Organization") + " Cache TTL, " + secs + ", ";
            if (secs < 300) throw new OrgCacheException(where + "below minimum allowed: 300 secs");
            if (secs > max) throw new OrgCacheException(where + "above maximum allowed: " + max + " secs");
        }
    }
}
