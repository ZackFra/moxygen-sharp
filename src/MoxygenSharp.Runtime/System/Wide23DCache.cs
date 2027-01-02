namespace Apex.System;

// Platform cache behavior observed on a Salesforce org.
public static partial class Cache
{
    // A partition type without allocated capacity accepts puts and keeps nothing.
    public static void DisablePartition(string partitionName, string cacheType)
    {
        Partition p = cacheType == "Session" ? Session.getPartition(partitionName) : Org.getPartition(partitionName);
        p.Disabled = true;
    }

    public partial class Partition
    {
        private const string BadKey = "Invalid Key, Key cannot be null or empty and must be alphanumeric";
        internal bool Disabled;

        internal CacheException NoSuchPartition(string partitionName) =>
            Error("Invalid partition" + (IsSession ? ":" : " -") + " partition '" + partitionName + "' does not exist.");

        internal string PartitionName(string partitionName)
        {
            if (string.IsNullOrWhiteSpace(partitionName)) throw new InvalidParamException("Partition name cannot be null or empty and must be alphanumeric");
            var parts = partitionName.Split('.');
            if (parts.Length == 1) parts = new[] { "local", parts[0] };
            if (parts[1].Length == 0) throw Error("Invalid partition: partition is null");
            if (parts[0].Length == 0) throw Error("Invalid partition" + (IsSession ? ":" : " -") + " partition is null");
            if (!parts[0].All(char.IsAsciiLetterOrDigit) || !parts[1].All(char.IsAsciiLetterOrDigit)) throw Error("Invalid partition: partition name must be alphanumeric.");
            return parts[0] + "." + parts[1];
        }

        private void CheckShape(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new InvalidParamException(BadKey);
            if (!IsRoot)
            {
                if (!key.All(char.IsAsciiLetterOrDigit)) throw new InvalidParamException(BadKey);
            }
            else if (key.Contains('.') && key.Split('.').Length != 3)
                throw new InvalidParamException("Invalid Key, Key is not properly qualified with partition and namespace. Valid key format is <namespace>.<partition>.<key>");
        }

        private Partition Lookup(ref string key)
        {
            CheckShape(key);
            var target = Route(ref key);
            target.CheckPut(key, null);
            return target;
        }

        private static void CheckBuilder(Type builder)
        {
            if (builder == null) throw new NullPointerException(ApexExceptions.NullMessage);
            if (builder.clr() is { } type && !typeof(CacheBuilder).IsAssignableFrom(type))
                throw new InvalidCacheBuilderException(builder.getName() + " does not implement CacheBuilder");
        }
    }
}
