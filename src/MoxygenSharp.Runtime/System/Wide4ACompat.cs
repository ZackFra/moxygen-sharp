using System.Text.RegularExpressions;
using System.Reflection;

namespace Apex.System
{
    public static partial class StatusCode
    {
        public const string INVALID_ACCESS_LEVEL = "INVALID_ACCESS_LEVEL";

        public static List<string> values() =>
            new(typeof(StatusCode).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.FieldType == typeof(string)).Select(f => (string)f.GetValue(null)).Distinct().OrderBy(v => v, StringComparer.Ordinal));
    }

    public static class Wide4ARuntime
    {
        // StatusCode is carried as a string.
        public static string name(this string value) => value ?? throw new NullPointerException(ApexExceptions.NullMessage);

        public static Database.QueryLocatorIterator LocatorIterator(object source) => source switch
        {
            null => throw new NullPointerException(ApexExceptions.NullMessage),
            Database.QueryLocator locator => locator.iterator(),
            IEnumerable<SObject> rows => new Database.QueryLocatorIterator(rows),
            _ => ((dynamic)source).iterator()
        };
    }

    public partial class Messaging
    {
        public partial class CustomNotification
        {
            private string notificationTypeId, targetId, targetPageRef, senderId;
            public void setNotificationTypeId(string value) => notificationTypeId = value;
            public void setTargetId(string value) => targetId = value;
            public void setTargetPageRef(string value) => targetPageRef = value;
            public void setSenderId(string value) => senderId = value;
        }
    }
}

namespace ConnectApi
{
    public enum CalloutStatus
    {
        Enabled, Disabled
    }

    public partial class NamedCredential
    {
        public CalloutStatus calloutStatus { get; set; }
    }

    public static partial class NamedCredentials
    {
        public static ExternalCredential updateExternalCredential(string fullName, ExternalCredentialInput requestBody)
        {
            var old = Find(External, fullName, "External credential");
            if (requestBody == null) throw new ConnectApiException("requestBody is required.");
            requestBody.developerName ??= fullName;
            External.Remove(fullName);
            try
            {
                var updated = createExternalCredential(requestBody);
                updated.id = old.id;
                updated.relatedNamedCredentials = old.relatedNamedCredentials;
                return updated;
            }
            catch
            {
                External[fullName] = old;
                throw;
            }
        }

        public static NamedCredential updateNamedCredential(string fullName, NamedCredentialInput requestBody)
        {
            var old = Find(Named, fullName, "Named credential");
            if (requestBody == null) throw new ConnectApiException("requestBody is required.");
            requestBody.developerName ??= fullName;
            Named.Remove(fullName);
            try
            {
                var updated = createNamedCredential(requestBody);
                updated.id = old.id;
                updated.calloutStatus = old.calloutStatus;
                return updated;
            }
            catch
            {
                Named[fullName] = old;
                throw;
            }
        }
    }
}

namespace Apex.System
{
    using global::System.Globalization;
    using global::System.Net;
    using global::System.Text.RegularExpressions;

    internal static class Wide4AHtml
    {
        private static readonly Regex Entity = new(@"&(#[0-9]+|#[xX][0-9a-fA-F]+|[A-Za-z][A-Za-z0-9]*);", RegexOptions.Compiled);

        public static string Unescape(string value, bool html4)
        {
            if (value == null) return string.Empty;
            if (value.IndexOf('&') < 0) return value;
            return Entity.Replace(value, m =>
            {
                var body = m.Groups[1].Value;
                if (body[0] == '#')
                {
                    var hex = body[1] is 'x' or 'X';
                    var ok = int.TryParse(body.Substring(hex ? 2 : 1), hex ? NumberStyles.AllowHexSpecifier : NumberStyles.None, CultureInfo.InvariantCulture, out var cp);
                    return ok && cp > 0 && cp <= 0x10FFFF && cp is < 0xD800 or > 0xDFFF ? char.ConvertFromUtf32(cp) : m.Value;
                }
                if (body == "apos") return m.Value;
                var decoded = WebUtility.HtmlDecode(m.Value);
                if (decoded == m.Value || decoded.Length != 1) return m.Value;
                return html4 || decoded[0] <= 255 ? decoded : m.Value;
            });
        }
    }

    internal static class Wide4ASoql
    {
        private static readonly Regex DayIn = new(@"(?<![\w.])DAY_ONLY\s*\(\s*([\w.]+)\s*\)\s*(NOT\s+)?IN\s*:\s*(\w+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static string Iso(Date d) => d.toDateTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

        // The engine does not read a bound collection after a date function.
        private const string Item = @"(?::\s*\w+|'(?:\\.|[^'\\])*')";
        private static readonly Regex BindList = new(@"(?<![\w.])(?<op>IN)\s*\(\s*(?<items>" + Item + @"(?:\s*,\s*" + Item + @")*)\s*\)", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex ItemRx = new(Item, RegexOptions.Compiled);

        // IN (:a, :b, 'c') becomes one bound collection.
        private static string CollapseBindLists(string soql, Map<string, object> binds)
        {
            if (soql.IndexOf(':') < 0 || soql.IndexOf('(') < 0) return soql;
            var masked = DataCompatRuntime.Mask(soql);
            var edits = new List<(int, int, string)>();
            foreach (Match m in BindList.Matches(soql))
            {
                if (!string.Equals(masked.Substring(m.Index, 2), m.Groups["op"].Value, StringComparison.Ordinal) || !m.Value.Contains(':')) continue;
                var values = new List<object>();
                var ok = true;
                foreach (Match item in ItemRx.Matches(m.Groups["items"].Value))
                {
                    var text = item.Value;
                    if (text[0] == '\'')
                    {
                        if (text.Contains('\\')) { ok = false; break; }
                        values.Add(text.Substring(1, text.Length - 2));
                    }
                    else if (SoqlCompat.TryBind(binds, text.Substring(1).Trim(), out var v) && v is string or ID or null) values.Add(v);
                    else { ok = false; break; }
                }
                if (!ok) continue;
                var name = "mxinlist" + edits.Count;
                binds[name] = values.All(v => v is ID) ? new List<ID>(values.Cast<ID>()) : new List<string>(values.Select(v => v?.ToString()));
                edits.Add((m.Index, m.Length, m.Groups["op"].Value + " :" + name + " "));
            }
            return SoqlCompat.Apply(soql, edits);
        }

        public static string Prepare(string soql, Map<string, object> binds)
        {
            if (binds != null) soql = Wide6CSoql.InlineBindLists(CollapseBindLists(soql, binds), binds);
            if (binds == null || soql.IndexOf("day_only", StringComparison.OrdinalIgnoreCase) < 0) return soql;
            var edits = new List<(int, int, string)>();
            var n = 0;
            foreach (Match m in DayIn.Matches(DataCompatRuntime.Mask(soql)))
            {
                if (!SoqlCompat.TryBind(binds, m.Groups[3].Value, out var bound) || bound is not IEnumerable<Date> days) continue;
                var field = m.Groups[1].Value;
                var negate = m.Groups[2].Success;
                var parts = new List<string>();
                foreach (var day in days.Where(d => d != null).Distinct())
                {
                    var a = "mxdayfrom" + n;
                    var b = "mxdayto" + n++;
                    binds[a] = Iso(day);
                    binds[b] = Iso(day.addDays(1));
                    parts.Add(negate ? $"({field} < :{a} OR {field} >= :{b})" : $"({field} >= :{a} AND {field} < :{b})");
                }
                if (parts.Count == 0) continue;
                edits.Add((m.Index, m.Length, "(" + string.Join(negate ? " AND " : " OR ", parts) + ")"));
            }
            return SoqlCompat.Apply(soql, edits);
        }
    }
}

namespace Apex.System
{
    public static partial class DataCompatRuntime
    {
        // ListPrice mirrors the price book entry.
        private static void DeriveListPrice(SObject stored)
        {
            var id = DataCompatRuntime.AsId(stored.GetStoredField("PricebookEntryId"));
            var entry = id == null ? null : Stored(id);
            if (entry == null) return;
            if (stored.GetStoredField("ListPrice") == null && entry.GetStoredField("UnitPrice") is { } price) stored.put("ListPrice", price);
            if (stored.GetStoredField("Product2Id") == null && entry.GetStoredField("Product2Id") is { } product) stored.put("Product2Id", product);
        }
    }
}

namespace Apex.System
{
    internal static class Wide4ADefaults
    {
        private static readonly Dictionary<string, int> Counters = new();

        internal static void Reset() => Counters.Clear();

        internal static void Apply(SObject stored)
        {
            switch (stored.ApiName)
            {
                case "Case": Number(stored, "CaseNumber"); break;
                case "Contract": Number(stored, "ContractNumber"); break;
                case "Order": Number(stored, "OrderNumber"); break;
                case "User":
                    if (stored.GetStoredField("UserType") == null) stored.put("UserType", "Standard");
                    break;
                case "Contact" or "Lead":
                    if (stored.GetStoredField("HasOptedOutOfEmail") == null) stored.put("HasOptedOutOfEmail", false);
                    break;
            }
        }

        // Case.IsClosed follows the status.
        internal static void Derive(SObject stored)
        {
            if (stored.ApiName != "Case") return;
            var status = Convert.ToString(stored.GetStoredField("Status")) ?? "";
            var closed = status.Contains("closed", StringComparison.OrdinalIgnoreCase) || status.Contains("completed", StringComparison.OrdinalIgnoreCase);
            stored.put("IsClosed", closed);
            if (closed && stored.GetStoredField("ClosedDate") == null) stored.put("ClosedDate", Datetime.now());
        }

        private static void Number(SObject stored, string field)
        {
            if (stored.GetStoredField(field) != null) return;
            var next = Counters.TryGetValue(field, out var n) ? n + 1 : 1001;
            Counters[field] = next;
            stored.put(field, next.ToString("00000000"));
        }

        internal static readonly string[] Tabs = { "Account", "Contact", "Lead", "Opportunity", "Case", "Campaign", "Task", "Product2", "Contract", "Order" };
    }
}

namespace Apex.System
{
    public static partial class SecurityRuntime
    {
        private static readonly Regex AssignedFlag = new(@"\bPermissionSetAssignment\b.*\bPermissionSet\.Permissions\w+", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.Compiled);

        // Flags that limit a user are off on the administrator profile.
        private static readonly HashSet<string> RestrictiveFlags = new(StringComparer.OrdinalIgnoreCase) { "ApiUserOnly", "ForceTwoFactor", "IsSsoEnabled", "PasswordNeverExpires", "PreventClassicExperience" };

        // Every user holds an assignment to the permission set their profile owns.
        private static readonly Regex CountedAssignment = new(@"^\s*SELECT\s+COUNT\(\s*\)\s+FROM\s+PermissionSetAssignment\s+WHERE\s+AssigneeId\s*=\s*\S+\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private static void FillProfileAssignments(string query)
        {
            if (query == null || query.IndexOf("PermissionSetAssignment", StringComparison.OrdinalIgnoreCase) < 0 || !(AssignedFlag.IsMatch(query) || CountedAssignment.IsMatch(query) || ProfileAssignment.IsMatch(query))) return;
            var owned = new Dictionary<string, ID>();
            foreach (var (id, d) in BySet)
                if (d.IsProfile && DataCompatRuntime.AsId(Stored(id)?.GetStoredField("ProfileId")) is { } p) owned[p.to15()] = id;
            var existing = All("PermissionSetAssignment").Select(a => DataCompatRuntime.AsId(a.GetStoredField("AssigneeId"))?.to15() + DataCompatRuntime.AsId(a.GetStoredField("PermissionSetId"))?.to15()).ToHashSet();
            var users = All("User").Select(u => (u.Id, Profile: DataCompatRuntime.AsId(u.GetStoredField("ProfileId")))).ToList();
            if (!users.Any(u => u.Id == DefaultUserId)) users.Add((DefaultUserId, AdminProfileId));
            foreach (var (user, profile) in users)
            {
                if (profile == null || !owned.TryGetValue(profile.to15(), out var set) || existing.Contains(user.to15() + set.to15())) continue;
                var row = new Apex.SObjects.PermissionSetAssignment { Id = ID.valueOf("0Pa" + user.to15().Substring(3)) };
                row.put("AssigneeId", user);
                row.put("PermissionSetId", set);
                LocalDatabase.StoreHandler(row);
            }
        }

        // Seeded profiles belong to standard users.
        public static void PrepareProfileAssignments(string query)
        {
            FillProfileAssignments(query);
        }
    }
}
