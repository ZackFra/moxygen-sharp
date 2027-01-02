namespace Apex.System
{
    public static partial class EventBus
    {
        public static Database.SaveResult publishWithAccessLevel(SObject eventRecord, object callback, System.AccessLevel level) => publish(eventRecord, callback);
        public static List<Database.SaveResult> publishWithAccessLevel(List<SObject> eventRecords, object callback, System.AccessLevel level) => publish(eventRecords, callback);
        public static Database.SaveResult publishWithAccessLevel(SObject eventRecord, object callback, System.AccessLevel? level) => publish(eventRecord, callback);
        public static List<Database.SaveResult> publishWithAccessLevel(List<SObject> eventRecords, object callback, System.AccessLevel? level) => publish(eventRecords, callback);

        // Apex declares these results as interfaces, so tests can implement their own.
        public interface SuccessResult
        {
            List<string> getEventUuids();
        }

        public interface FailureResult
        {
            List<string> getEventUuids();
        }

        private sealed class PublishedSuccess : SuccessResult
        {
            private readonly List<string> uuids;
            public PublishedSuccess(List<string> uuids) { this.uuids = uuids; }
            public List<string> getEventUuids() => uuids;
        }

        private sealed class PublishedFailure : FailureResult
        {
            private readonly List<string> uuids;
            public PublishedFailure(List<string> uuids) { this.uuids = uuids; }
            public List<string> getEventUuids() => uuids;
        }
    }

    public static class FlexQueue
    {
        internal static readonly global::System.Collections.Generic.List<ID> Order = new();

        internal static void Prune() => Order.RemoveAll(id => AsyncRuntime.Find(id)?.Status != "Holding");

        private static bool Move(ID job, Func<int> target)
        {
            Prune();
            if (job == null) throw new NullPointerException("Argument 1 cannot be null");
            var at = Order.FindIndex(x => x == job);
            if (at < 0) throw new NoSuchElementException("Job with id " + ID.valueOf(job.ToString()) + " not found in the queue");
            var id = Order[at];
            Order.RemoveAt(at);
            var to = target();
            if (to < 0 || to == at) { Order.Insert(at, id); return false; }
            Order.Insert(to, id);
            return true;
        }

        public static bool moveJobToFront(ID jobId) => Move(jobId, () => 0);
        public static bool moveJobToEnd(ID jobId) => Move(jobId, () => Order.Count);
        public static bool moveBeforeJob(ID jobToMoveId, ID jobInQueueId) => jobToMoveId != jobInQueueId && Move(jobToMoveId, () => Order.FindIndex(x => x == jobInQueueId));
        public static bool moveAfterJob(ID jobToMoveId, ID jobInQueueId) => jobToMoveId != jobInQueueId && Move(jobToMoveId, () => Order.FindIndex(x => x == jobInQueueId) is var i && i >= 0 ? i + 1 : -1);
    }

    public static partial class Test
    {
        public static void enqueueBatchJobs(int numberOfJobs)
        {
            AsyncRuntime.EnqueueTestBatches(numberOfJobs);
        }

        public static List<ID> getFlexQueueOrder() { FlexQueue.Prune(); return new(FlexQueue.Order); }
    }

    public static partial class aiplatform
    {
        public partial class ModelsAPI
        {
            public class createChatGenerations_ResponseException : ModelsAPIException { public createChatGenerations_ResponseException(string message) : base(message) { } }
            public class createGenerations_ResponseException : ModelsAPIException { public createGenerations_ResponseException(string message) : base(message) { } }
            public class createEmbeddings_ResponseException : ModelsAPIException { public createEmbeddings_ResponseException(string message) : base(message) { } }
        }

        // The transpiler can capitalize this member after the Generation sObject.
        public partial class ModelsAPI_GenerationResponse
        {
            public ModelsAPI_GenerationDetails Generation { get => generation; set => generation = value; }
        }
    }
}

namespace Apex.System
{
    public static partial class RecipesCompat
    {
        private static readonly Dictionary<string, (string Label, bool Bosses)> PublicGroups = new(StringComparer.OrdinalIgnoreCase);

        public static void RegisterPublicGroup(string name, string xml)
        {
            var root = global::System.Xml.Linq.XDocument.Parse(xml).Root;
            PublicGroups[name] = (Text(root, "name") ?? name, Text(root, "doesIncludeBosses") != "false");
        }

        // Public groups declared in metadata exist before any test runs.
        private static void SeedPublicGroups(string soql)
        {
            if (PublicGroups.Count == 0 || SharingRuntime.SeedsPublicGroups || soql.IndexOf("Group", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (CorpusApiRuntime.Stored(ID.valueOf("00GRCP000100001")) != null) return;
            var n = 100000;
            foreach (var (name, g) in PublicGroups.OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
                Put("Group", "00G", ++n, ("DeveloperName", name), ("Name", g.Label), ("Type", "Regular"), ("DoesIncludeBosses", g.Bosses), ("DoesSendEmailToMembers", false));
        }
    }
}

namespace Apex.System
{
    public static class Wide6ACompat
    {
        // JSON may carry sObject datetimes as epoch milliseconds, quoted or not.
        internal static Datetime EpochDatetime(object value)
        {
            switch (value)
            {
                case long l: return Datetime.newInstance(l);
                case int i: return Datetime.newInstance(i);
                case string s when s.Length is >= 6 and <= 15 && s.All(char.IsAsciiDigit): return Datetime.newInstance(long.Parse(s));
                default: return null;
            }
        }

        // Salesforce accepts both PKCS#8 and PKCS#1 RSA private keys.
        internal static void ImportRsa(global::System.Security.Cryptography.RSA rsa, byte[] key)
        {
            try { rsa.ImportPkcs8PrivateKey(key, out _); }
            catch (global::System.Security.Cryptography.CryptographicException)
            {
                rsa.ImportRSAPrivateKey(key, out _);
            }
        }

        // A nested parent object in JSON may omit its attributes; the relationship then decides its type.
        internal static string ParentType(SObject owner, string key)
        {
            if (owner?.ApiName == null || key == null || SoqlCompat.Field(owner.ApiName, key) != null) return null;
            var field = SoqlCompat.Relationship(owner.ApiName, key);
            if (field != null)
            {
                var targets = field.getReferenceTo();
                if (targets == null || targets.Count == 0) return null;
                return targets.Count == 1 ? targets[0].ToString() : "SObject";
            }
            var prop = owner.GetType().GetProperty(key, global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.IgnoreCase | global::System.Reflection.BindingFlags.DeclaredOnly);
            if (prop == null || !typeof(SObject).IsAssignableFrom(prop.PropertyType)) return null;
            if (prop.PropertyType != typeof(SObject)) return prop.PropertyType.Name;
            return SchemaCatalog.Contains(key) ? key : "SObject";
        }

        // Equality on multiselect picklists ignores the order of the selected values.
        public static object MultiKey(object value)
        {
            if (value is not string s || s.IndexOf(';') < 0) return value;
            return string.Join(";", s.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(v => v.ToLowerInvariant()).Distinct().OrderBy(v => v, StringComparer.Ordinal));
        }
    }
}

namespace Apex.System
{
    internal static partial class StandardRecordDefaults
    {
        // Owners are users or groups; ids of other well-known records are rejected.
        internal static Database.Error CheckOwnerType(SObject r, bool inserting)
        {
            if (lenient > 0 || CorpusApiRuntime.IsDeletedHandler == null) return null;
            if (r?.ApiName is not ("Account" or "Contact" or "Opportunity" or "Case" or "Lead")) return null;
            var prior = inserting || r.Id == null ? null : CorpusApiRuntime.Stored(r.Id);
            if (Changed(r, prior, "OwnerId") is not { } owner) return null;
            var full = owner.to15();
            return full[..3] is "001" or "003" or "006" or "500" or "00Q" or "00P" or "00T"
                ? Err(StatusCode.FIELD_INTEGRITY_EXCEPTION, "Owner ID: id value of incorrect type: " + ID.valueOf(full), "OwnerId")
                : null;
        }
    }
}

namespace Apex.System
{
    public partial class SObject
    {
        [global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private void CheckTokenOwner(SObjectField token)
        {
            if (token == null || !(StrictObject(ApiName) || ApiName == "User")) return;
            var d = token.getDescribe();
            var owner = d?.getSObjectType()?.ToString();
            if (owner == null || string.Equals(owner, ApiName, StringComparison.OrdinalIgnoreCase) || !(StrictObject(owner) || owner == "User")) return;
            if (CalledByUser()) throw new SObjectException($"{owner}.{d.getName()} does not belong to SObject type {ApiName}");
        }
    }
}

namespace Apex.System
{
    public static partial class SharingRuntime
    {
        internal static bool SeedsPublicGroups => Rules.Count > 0;
    }
}
