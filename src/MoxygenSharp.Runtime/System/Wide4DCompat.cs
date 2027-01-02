using System.Text.RegularExpressions;

namespace Apex.System
{
    public static partial class WebServiceCallout
    {
        // WSDL2Apex stubs pass a typed response map.
        public static void invoke<T>(object stub, object request, Map<string, T> response, List<string> infoArray)
        {
            var shared = new Map<string, object>();
            foreach (var pair in response) shared.put(pair.Key, pair.Value);
            invoke(stub, request, shared, infoArray);
            foreach (var pair in shared) response.put(pair.Key, (T)pair.Value);
        }
    }
}

namespace Apex.System
{
    // Salesforce Models API surface. No model is hosted locally, so calls fail as an unavailable service.
    public static partial class aiplatform
    {
        public partial class ModelsAPI
        {
            public class ModelsAPIException : Exception
            {
                public int responseCode { get; set; }
                public ModelsAPIException(string message) : base(message) { }
            }
            public class createChatGenerations_Request
            {
                public string modelName { get; set; }
                public ModelsAPI_ChatGenerationsRequest body { get; set; }
            }
            public class createChatGenerations_Response
            {
                public int responseCode { get; set; }
                public ModelsAPI_ChatGenerationsResponse Code200 { get; set; }
            }
            public class createGenerations_Request
            {
                public string modelName { get; set; }
                public ModelsAPI_GenerationRequest body { get; set; }
            }
            public class createGenerations_Response
            {
                public int responseCode { get; set; }
                public ModelsAPI_GenerationResponse Code200 { get; set; }
            }
            public class createEmbeddings_Request
            {
                public string modelName { get; set; }
                public ModelsAPI_EmbeddingRequest body { get; set; }
            }
            public class createEmbeddings_Response
            {
                public int responseCode { get; set; }
                public ModelsAPI_EmbeddingResponse Code200 { get; set; }
            }

            private const string Unavailable = "Models API is not available in this environment";
            public createChatGenerations_Response createChatGenerations(createChatGenerations_Request request) => throw new createChatGenerations_ResponseException(Unavailable) { responseCode = 503 };
            public createGenerations_Response createGenerations(createGenerations_Request request) => throw new createGenerations_ResponseException(Unavailable) { responseCode = 503 };
            public createEmbeddings_Response createEmbeddings(createEmbeddings_Request request) => throw new createEmbeddings_ResponseException(Unavailable) { responseCode = 503 };
        }

        public class ModelsAPI_ChatGenerationsRequest
        {
            public List<ModelsAPI_ChatMessageRequest> messages { get; set; }
            public string localization { get; set; }
            public Map<string, object> tags { get; set; }
        }
        public class ModelsAPI_ChatMessageRequest { public string role { get; set; } public string content { get; set; } }
        public class ModelsAPI_ChatGenerationsResponse { public string id { get; set; } public string ID { get => id; set => id = value; } public ModelsAPI_ChatGenerationDetails generationDetails { get; set; } }
        public class ModelsAPI_ChatGenerationDetails { public List<ModelsAPI_ChatMessage> generations { get; set; } public Map<string, object> parameters { get; set; } }
        public class ModelsAPI_ChatMessage { public string id { get; set; } public string ID { get => id; set => id = value; } public string role { get; set; } public string content { get; set; } public Map<string, object> parameters { get; set; } }
        public class ModelsAPI_GenerationRequest { public string prompt { get; set; } public string localization { get; set; } public Map<string, object> tags { get; set; } }
        public partial class ModelsAPI_GenerationResponse { public string id { get; set; } public string ID { get => id; set => id = value; } public ModelsAPI_GenerationDetails generation { get; set; } }
        public class ModelsAPI_GenerationDetails { public string id { get; set; } public string ID { get => id; set => id = value; } public string generatedText { get; set; } public Map<string, object> parameters { get; set; } }
        public class ModelsAPI_EmbeddingRequest { public List<string> input { get; set; } }
        public class ModelsAPI_EmbeddingResponse { public List<ModelsAPI_Embedding> embeddings { get; set; } }
        public class ModelsAPI_Embedding { public List<double> embedding { get; set; } public int index { get; set; } }
    }
}

namespace Apex.System
{
    // Order.StatusCode follows Status and Order.TotalAmount sums the line items.
    internal static class OrderDerived
    {
        private static decimal Amount(object v) => v == null ? 0m : Convert.ToDecimal(ApexBoxing.Unbox(v), global::System.Globalization.CultureInfo.InvariantCulture);

        internal static void AfterSave<T>(List<SObject> records, List<T> results, bool updating) where T : Database.SaveResult
        {
            HashSet<ID> orders = null;
            for (var i = 0; i < records.Count; i++)
            {
                var type = records[i]?.ApiName;
                if (type is not ("Order" or "OrderItem") || results[i] == null || !results[i].isSuccess()) continue;
                var stored = CorpusApiRuntime.Stored(records[i].Id ?? results[i].getId());
                if (stored == null) continue;
                if (type == "OrderItem")
                {
                    if (DataCompatRuntime.AsId(stored.GetStoredField("OrderId")) is { } parent) (orders ??= new()).Add(parent);
                    continue;
                }
                var status = Convert.ToString(stored.GetStoredField("Status"));
                if (!string.IsNullOrEmpty(status)) stored.put("StatusCode", status.Equals("Draft", StringComparison.OrdinalIgnoreCase) ? "Draft" : "Activated");
                if (!updating && stored.GetStoredField("TotalAmount") == null) stored.put("TotalAmount", 0.00m);
            }
            Refresh(orders);
        }

        internal static HashSet<ID> Parents(List<SObject> records)
        {
            HashSet<ID> orders = null;
            if (records == null) return null;
            foreach (var r in records)
                if (r?.ApiName == "OrderItem" && DataCompatRuntime.AsId(CorpusApiRuntime.Stored(r.Id)?.GetStoredField("OrderId")) is { } parent) (orders ??= new()).Add(parent);
            return orders;
        }

        internal static void Refresh(HashSet<ID> orders)
        {
            if (orders == null) return;
            var totals = orders.ToDictionary(o => o, _ => 0.00m);
            foreach (var line in CorpusApiRuntime.All("OrderItem"))
                if (DataCompatRuntime.AsId(line.GetStoredField("OrderId")) is { } parent && totals.ContainsKey(parent)) totals[parent] += Amount(line.GetStoredField("TotalPrice"));
            foreach (var (id, total) in totals) CorpusApiRuntime.Stored(id)?.put("TotalAmount", total);
        }
    }
}

namespace Apex.System
{
    public static class MixedSortKeys
    {
        private static bool Number(object v, out decimal d)
        {
            v = ApexBoxing.Unbox(v);
            d = 0m;
            if (v is not (int or long or decimal or double or float or short)) return false;
            d = Convert.ToDecimal(v, global::System.Globalization.CultureInfo.InvariantCulture);
            return true;
        }

        // Stored values of one field can arrive in different CLR representations.
        public static bool TryCompare(object x, object y, out int result)
        {
            result = 0;
            if (x.GetType() == y.GetType() && x is int or decimal or string or bool or ID or Time) return false;
            if (Number(x, out var a) && Number(y, out var b)) { result = a.CompareTo(b); return true; }
            if (x is ID or string && y is ID or string) { result = string.CompareOrdinal(x.ToString(), y.ToString()); return true; }
            if (x is Date or Datetime && y is Date or Datetime)
            {
                static long T(object v) => v is Date d ? d.toDatetime().getTime() : ((Datetime)v).getTime();
                result = T(x).CompareTo(T(y));
                return true;
            }
            return false;
        }
    }
}

namespace Apex.System
{
    public static partial class Math
    {
        public static long mod(long a, long b) => Wide16ACompat.Mod(a, b);
        public static long mod(long a, int b) => Wide16ACompat.Mod(a, b);
        public static long mod(int a, long b) => Wide16ACompat.Mod(a, b);
        
    }

    public static class QueueableState
    {
        public static Datetime Rolled(Datetime midnight, int hour, int minute, int second)
        {
            var total = hour * 3600L + minute * 60L + second;
            return midnight.addSeconds((int)total);
        }

        // HttpRequest state cannot travel with a queued job; the failed attempt still counts.
        public static void Check(object job)
        {
            if (job == null || !Holds(job, new global::System.Collections.Generic.HashSet<object>(global::System.Collections.Generic.ReferenceEqualityComparer.Instance), 0)) return;
            Limits.recordQueueable();
            throw new SerializationException("Not Serializable: System.HttpRequest");
        }

        private static bool Holds(object v, global::System.Collections.Generic.HashSet<object> seen, int depth)
        {
            if (v == null || depth > 20) return false;
            if (v is HttpRequest) return true;
            var t = v.GetType();
            if (t.IsValueType || v is string || v is SObject || v is Delegate || !seen.Add(v)) return false;
            if (t.Assembly == typeof(QueueableState).Assembly || t.Assembly == typeof(object).Assembly) return false;
            const global::System.Reflection.BindingFlags F = global::System.Reflection.BindingFlags.Instance | global::System.Reflection.BindingFlags.Public | global::System.Reflection.BindingFlags.NonPublic | global::System.Reflection.BindingFlags.DeclaredOnly;
            for (; t != null && t != typeof(object); t = t.BaseType)
                foreach (var f in t.GetFields(F))
                {
                    if (f.FieldType.IsValueType || f.FieldType == typeof(string)) continue;
                    global::System.Reflection.MemberInfo m = f;
                    if (f.Name.StartsWith("<") && f.Name.IndexOf('>') > 1) m = (global::System.Reflection.MemberInfo)t.GetProperty(f.Name[1..f.Name.IndexOf('>')], F) ?? f;
                    if (f.IsNotSerialized || m.GetCustomAttributes(true).Any(a => a.GetType().Name.StartsWith("Transient"))) continue;
                    if (Holds(f.GetValue(v), seen, depth + 1)) return true;
                }
            return false;
        }
    }
}

namespace Apex.System
{
    public static class StandardDescribe
    {
        public static bool ReadOnly(string o, string f) => f == "Name" && o is "Contact" or "Lead" or "User" || Wide7CCompat.DerivedLineField(o, f);
        public static bool Required(string o, string f) => (o, f) is ("Lead", "Status") or ("Opportunity", "StageName") or ("Opportunity", "CloseDate");
        public static int Length(string o, string f) => (o, f) switch
        {
            ("Contact" or "Lead" or "User", "FirstName") => 40,
            ("Contact" or "Lead" or "User", "LastName") => 80,
            ("Contact" or "Lead" or "User", "Name") => 121,
            ("Contact" or "Lead", "Title") => 128,
            ("Contact" or "User", "Department") => 80,
            ("User", "Title") or ("User", "CompanyName") => 80,
            ("Opportunity", "Name") => 120,
            ("Account", "AccountNumber") or ("Account", "TickerSymbol") => f == "TickerSymbol" ? 20 : 40,
            (_, _) when o != null && !o.Contains("__") && f != null && f.EndsWith("PostalCode") => 20,
            (_, _) when o != null && !o.Contains("__") && f != null && f is "City" or "BillingCity" or "ShippingCity" or "MailingCity" or "OtherCity" => 40,
            _ => 0
        };
        public static string Label(string o) => o == null || o.Contains("__") || !StandardCatalog.Contains(o) && o is not ("ApexClass" or "ApexTrigger") ? o
            : Regex.Replace(o, "(?<=[a-z])(?=[A-Z])", " ");
    }
}

namespace Apex.System
{
    internal static class SetupReferences
    {
        // Setup junction rows need the session or connected app they point at.
        internal static void CheckInsert(List<SObject> records, bool allOrNone)
        {
            if (!allOrNone || records == null) return;
            for (var i = 0; i < records.Count; i++)
            {
                var r = records[i];
                var field = r?.ApiName switch { "SessionPermSetActivation" => "AuthSessionId", "SetupEntityAccess" => "SetupEntityId", _ => null };
                if (field == null || DataCompatRuntime.AsId(r.GetStoredField(field)) is not { } id) continue;
                var prefix = id.ToString()[..3];
                if (prefix is not ("0Ak" or "0xI") || CorpusApiRuntime.Stored(id) != null) continue;
                throw TriggerDispatcher.DmlFailure("insert", i, null, new Database.Error { statusCode = StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, message = "insufficient access rights on cross-reference id: " + id.to15() });
            }
        }
    }
}

namespace Apex.System
{
    public static class Wide4DValues
    {
        // Apex isNumeric accepts digits only.
        public static bool Digits(string s) => !string.IsNullOrEmpty(s) && s.All(char.IsDigit);

        internal static void TaskClosed(SObject row)
        {
            if (row?.ApiName != "Task") return;
            var status = Convert.ToString(row.GetStoredField("Status")) ?? "";
            row.PutInternal("IsClosed", status.Contains("completed", StringComparison.OrdinalIgnoreCase) || status.Contains("closed", StringComparison.OrdinalIgnoreCase));
        }

        // A case opened for a contact belongs to that contact's account.
        internal static void CaseAccount(SObject stored)
        {
            if (stored.ApiName != "Case" || stored.GetStoredField("AccountId") != null) return;
            if (DataCompatRuntime.AsId(stored.GetStoredField("ContactId")) is { } c && CorpusApiRuntime.Stored(c)?.GetStoredField("AccountId") is { } a) stored.put("AccountId", a);
        }
    }
}
