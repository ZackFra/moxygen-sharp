using System.Globalization;
using System.Xml.Linq;

namespace Apex.ApexSharp.ApexAttributes
{
    [AttributeUsage(AttributeTargets.All, AllowMultiple = true)]
    public sealed class WebServiceAttribute : Attribute { }
}

namespace Apex.System
{
    // Values of standard picklists: declared in standardValueSets metadata, or the defaults of a new org.
    public static class StandardValueSets
    {
        internal sealed record Entry(string Value, string Label, bool Default, bool Active, XElement Source)
        {
            public string Get(string name) => Source?.Elements().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim();
            public bool? Flag(string name) => bool.TryParse(Get(name), out var b) ? b : null;
        }

        private static readonly Dictionary<string, string[]> Targets = new(StringComparer.OrdinalIgnoreCase)
        {
            ["OpportunityStage"] = new[] { "Opportunity.StageName" },
            ["OpportunityType"] = new[] { "Opportunity.Type" },
            ["LeadStatus"] = new[] { "Lead.Status" },
            ["LeadSource"] = new[] { "Lead.LeadSource", "Contact.LeadSource", "Opportunity.LeadSource" },
            ["CaseStatus"] = new[] { "Case.Status" },
            ["CaseOrigin"] = new[] { "Case.Origin" },
            ["CasePriority"] = new[] { "Case.Priority" },
            ["CaseReason"] = new[] { "Case.Reason" },
            ["CaseType"] = new[] { "Case.Type" },
            ["TaskStatus"] = new[] { "Task.Status" },
            ["TaskPriority"] = new[] { "Task.Priority" },
            ["TaskType"] = new[] { "Task.Type" },
            ["EventType"] = new[] { "Event.Type" },
            ["AccountType"] = new[] { "Account.Type" },
            ["AccountRating"] = new[] { "Account.Rating", "Lead.Rating" },
            ["AccountOwnership"] = new[] { "Account.Ownership" },
            ["Industry"] = new[] { "Account.Industry", "Lead.Industry" },
            ["CampaignType"] = new[] { "Campaign.Type" },
            ["CampaignStatus"] = new[] { "Campaign.Status" },
            ["CampaignMemberStatus"] = new[] { "CampaignMember.Status" },
            ["ContractStatus"] = new[] { "Contract.Status" },
            ["OrderStatus"] = new[] { "Order.Status" },
            ["OrderType"] = new[] { "Order.Type" },
            ["QuoteStatus"] = new[] { "Quote.Status" },
            ["AssetStatus"] = new[] { "Asset.Status" },
            ["Product2Family"] = new[] { "Product2.Family" },
            ["ContactRole"] = new[] { "OpportunityContactRole.Role" },
            ["Salutation"] = new[] { "Contact.Salutation", "Lead.Salutation" },
        };

        private static readonly string[] Sources = { "Web", "Phone Inquiry", "Partner Referral", "Purchased List", "Other" };

        private static readonly Dictionary<string, string[]> Defaults = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Campaign.Type"] = new[] { "Conference", "Webinar", "Trade Show", "Public Relations", "Partners", "Referral Program", "Advertisement", "Banner Ads", "Direct Mail", "Email", "Telemarketing", "Other" },
            ["Campaign.Status"] = new[] { "Planned", "In Progress", "Completed", "Aborted" },
            ["Opportunity.Type"] = new[] { "Existing Customer - Upgrade", "Existing Customer - Replacement", "Existing Customer - Downgrade", "New Customer" },
            ["Lead.LeadSource"] = Sources,
            ["Contact.LeadSource"] = Sources,
            ["Opportunity.LeadSource"] = Sources,
            ["Account.Rating"] = new[] { "Hot", "Warm", "Cold" },
            ["Lead.Rating"] = new[] { "Hot", "Warm", "Cold" },
            ["Account.Type"] = new[] { "Prospect", "Customer - Direct", "Customer - Channel", "Channel Partner / Reseller", "Installation Partner", "Technology Partner", "Other" },
            ["Case.Origin"] = new[] { "Phone", "Email", "Web" },
            ["Case.Priority"] = new[] { "High", "Medium", "Low" },
        };

        private static readonly Dictionary<string, Entry[]> Declared = new(StringComparer.OrdinalIgnoreCase);

        public static void Register(string name, string xml)
        {
            if (!Targets.TryGetValue(name, out var targets)) return;
            var root = XDocument.Parse(xml).Root;
            var entries = root.Elements().Where(e => e.Name.LocalName == "standardValue").Select(e =>
            {
                var probe = new Entry(null, null, false, true, e);
                var value = probe.Get("fullName");
                return new Entry(value, probe.Get("label") ?? value, probe.Flag("default") == true, probe.Flag("isActive") != false, e);
            }).Where(e => !string.IsNullOrEmpty(e.Value)).ToArray();
            if (entries.Length == 0) return;
            if (new Entry(null, null, false, true, root).Flag("sorted") == true) entries = entries.OrderBy(e => e.Label, StringComparer.OrdinalIgnoreCase).ToArray();
            foreach (var t in targets) Declared[t] = entries;
        }

        internal static bool TryDeclaredDefault(FieldDef field, out string value)
        {
            value = null;
            if (Declared.Count == 0 || !Declared.TryGetValue(field.ObjectName + "." + field.Name, out var entries)) return false;
            value = entries.FirstOrDefault(e => e.Default)?.Value;
            return true;
        }

        internal static Entry DeclaredEntry(string owner, string field, string value) =>
            Declared.Count > 0 && value != null && Declared.TryGetValue(owner + "." + field, out var entries)
                ? entries.FirstOrDefault(e => string.Equals(e.Value, value, StringComparison.OrdinalIgnoreCase)) : null;

        internal static FieldDef Apply(FieldDef field)
        {
            if (field.Name == "Subject" && field.ObjectName is "Task" or "Event") return OrgACompat.Picklist(field);
            if (field.Type is not (DisplayType.PICKLIST or DisplayType.COMBOBOX) || field.ObjectName == null || field.Name == null || field.Name.EndsWith("__c", StringComparison.Ordinal)) return field;
            var key = field.ObjectName + "." + field.Name;
            if (Declared.Count > 0 && Declared.TryGetValue(key, out var entries))
                return field with
                {
                    PicklistValues = entries.Select(e => e.Value).ToArray(),
                    PicklistLabels = entries.Select(e => e.Label).ToArray(),
                    PicklistActive = entries.Select(e => e.Active).ToArray(),
                    PicklistDefault = entries.FirstOrDefault(e => e.Default)?.Value
                };
            if (field.PicklistValues is not { Length: > 0 } && Defaults.TryGetValue(key, out var values)) return field with { PicklistValues = values, PicklistDefault = field.PicklistDefault ?? OrgACompat.Find(field.ObjectName, field.Name)?.Default as string };
            return OrgACompat.Picklist(field);
        }

        internal static void ApplyStatus(SObject row, string owner, string field, string value)
        {
            if (Declared.Count == 0 || !Declared.TryGetValue(owner + "." + field, out var entries)) return;
            var e = entries.FirstOrDefault(x => x.Value == value);
            if (e == null) return;
            void Put(string column, object v) { if (v != null && FormulaRuntime.FlowField(row.ApiName, column) != null) row.put(column, v); }
            Put("IsClosed", e.Flag("closed"));
            Put("IsWon", e.Flag("won"));
            Put("IsConverted", e.Flag("converted"));
            Put("IsHighPriority", e.Flag("highPriority"));
            if (decimal.TryParse(e.Get("probability"), NumberStyles.Number, CultureInfo.InvariantCulture, out var p)) Put("DefaultProbability", p);
            if (e.Get("forecastCategory") is { Length: > 0 } c)
            {
                Put("ForecastCategory", c);
                Put("ForecastCategoryName", c is "BestCase" ? "Best Case" : c is "Forecast" ? "Commit" : c);
            }
        }
    }

    public static partial class SecurityRuntime
    {
        // An assignment is active until it expires or is revoked.
        public static void FillAssignmentState(string query)
        {
            if (query == null || (query.IndexOf("IsActive", StringComparison.OrdinalIgnoreCase) < 0 && query.IndexOf("IsRevoked", StringComparison.OrdinalIgnoreCase) < 0)) return;
            if (query.IndexOf("PermissionSetAssignment", StringComparison.OrdinalIgnoreCase) < 0 && query.IndexOf("Assignments", StringComparison.OrdinalIgnoreCase) < 0) return;
            foreach (var row in All("PermissionSetAssignment"))
            {
                if (row.GetStoredField("IsActive") != null) continue;
                var revoked = row.GetStoredField("IsRevoked") is true;
                var expires = GeneratedFieldAccess.Stamp(row.GetStoredField("ExpirationDate"));
                row.put("IsRevoked", revoked);
                row.put("IsActive", !revoked && (expires == null || expires.getTime() > Datetime.now().getTime()));
                LocalDatabase.StoreHandler(row);
            }
        }
    }

    internal static class Wide4ECompat
    {
        // Comparing a Date with a Datetime promotes the Date to midnight GMT.
        public static bool SameInstant(object left, object right, out bool same)
        {
            same = false;
            if (left is Date d && right is Datetime t) { same = d.toDatetime().getTime() == t.getTime(); return true; }
            if (left is Datetime t2 && right is Date d2) { same = d2.toDatetime().getTime() == t2.getTime(); return true; }
            return false;
        }

        // Flow lookups read the same seeded setup rows that SOQL does.
        public static void PrepareFlowLookup(string type)
        {
            if (type == null || type.Contains("__")) return;
            CorpusApiRuntime.Prepare("SELECT Id FROM " + type, new Map<string, object>());
        }

        private static readonly global::System.Text.RegularExpressions.Regex MisplacedClause = new(
            @"\b(?:for\s+(?:update|view|reference)|all\s+rows)\s+(?:limit|offset|order\s+by)\b",
            global::System.Text.RegularExpressions.RegexOptions.IgnoreCase | global::System.Text.RegularExpressions.RegexOptions.Compiled);

        // Dynamic SOQL with unbalanced parentheses or clauses out of order fails with a QueryException.
        public static bool Malformed(string query)
        {
            if (MisplacedClause.IsMatch(DataCompatRuntime.Mask(query))) return true;
            var depth = 0;
            var quoted = false;
            for (var i = 0; i < query.Length; i++)
            {
                var c = query[i];
                if (quoted) { if (c == '\\') i++; else if (c == '\'') quoted = false; }
                else if (c == '\'') quoted = true;
                else if (c == '(') depth++;
                else if (c == ')' && --depth < 0) return true;
            }
            return depth != 0;
        }
    }
}

namespace Apex.System
{
    public static partial class SecurityRuntime
    {
        private static readonly Dictionary<string, string[]> PrincipalAccess = new(StringComparer.OrdinalIgnoreCase);

        private static void ReadPrincipalAccess(string name, bool profile, XElement root)
        {
            var granted = root.Elements().Where(e => e.Name.LocalName == "externalCredentialPrincipalAccesses" && Flag(e, "enabled"))
                .Select(e => Text(e, "externalCredentialPrincipal")).Where(p => p != null).ToArray();
            if (granted.Length > 0) PrincipalAccess[(profile ? "P:" : "S:") + name] = granted;
        }

        // Access to an external credential principal is a SetupEntityAccess row.
        public static void FillPrincipalAccess(string query)
        {
            if (PrincipalAccess.Count == 0 || query == null || query.IndexOf("SetupEntityAccess", StringComparison.OrdinalIgnoreCase) < 0) return;
            if (Stored(ID.valueOf("0J0ECP000000001")) != null) return;
            var principals = PrincipalAccess.Values.SelectMany(v => v).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(v => v, StringComparer.OrdinalIgnoreCase).ToList();
            var n = 0;
            foreach (var (id, d) in BySet)
            {
                if (!PrincipalAccess.TryGetValue((d.IsProfile ? "P:" : "S:") + d.Name, out var granted)) continue;
                foreach (var p in granted)
                    LocalDatabase.StoreHandler(new Apex.SObjects.SetupEntityAccess
                    {
                        Id = ID.valueOf("0J0ECP" + (++n).ToString("000000000")), ParentId = id,
                        SetupEntityId = ID.valueOf("0puECP" + (principals.IndexOf(p) + 1).ToString("000000000")),
                        SetupEntityType = "ExternalCredentialParameter"
                    });
            }
        }
    }
}

namespace Apex.System
{
    public partial class SObject
    {
        private Dictionary<string, object> formattedFields;

        // An unaliased FORMAT() replaces the value read through SObject.get with its localized text.
        internal void PutFormatted(string path, object value)
        {
            var dot = path.IndexOf('.');
            if (dot < 0)
            {
                (formattedFields ??= new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase))[path] = value;
                return;
            }
            var relationship = path.Substring(0, dot);
            if (!parents.TryGetValue(relationship, out var parent))
            {
                parent = getSObject(relationship);
                if (parent == null) return;
                parent = (SObject)parent.clone(true, true, true, true);
                parents[relationship] = parent;
            }
            parent?.PutFormatted(path.Substring(dot + 1), value);
        }
    }
}

namespace Apex.System
{
    public partial class DescribeFieldResult
    {
        // Standard fields that upsert can match on besides Id.
        private bool IsStandardIdLookup() => (objectType?.ToString()?.ToLowerInvariant(), getName()?.ToLowerInvariant()) is
            ("contact" or "lead", "email") or ("user", "email" or "username" or "federationidentifier");
    }
}

namespace Apex.System
{
    public static partial class CorpusApiRuntime
    {
        // Calculating a permission set group copies its members' setup access onto the group's permission set.
        internal static void AggregateGroupAccess(ID groupSet)
        {
            if (groupSet == null || LocalDatabase.StoreHandler == null) return;
            SecurityRuntime.Seed();
            var members = GroupMembers(groupSet).ToHashSet();
            var muting = MutingSets(groupSet);
            members.ExceptWith(muting);
            var muted = MutedEntities(muting);
            var rows = All("SetupEntityAccess").ToList();
            var have = rows.Where(r => DataCompatRuntime.AsId(r.GetStoredField("ParentId")) == groupSet)
                .Select(r => DataCompatRuntime.AsId(r.GetStoredField("SetupEntityId"))).ToHashSet();
            foreach (var row in rows)
            {
                if (!members.Contains(DataCompatRuntime.AsId(row.GetStoredField("ParentId")))) continue;
                var entity = DataCompatRuntime.AsId(row.GetStoredField("SetupEntityId"));
                if (entity == null || muted.Contains(entity.to15()) || !have.Add(entity)) continue;
                Store("SetupEntityAccess", ("ParentId", groupSet), ("SetupEntityId", entity), ("SetupEntityType", row.GetStoredField("SetupEntityType")));
            }
        }

        // Nobody has access to a record in the recycle bin.
        private static void RevokeAccess(ID user, ID record)
        {
            if (!Access.TryGetValue(user.to15() + record.to15(), out var row) || Stored(row) is not { } existing) return;
            foreach (var field in new[] { "HasReadAccess", "HasEditAccess", "HasDeleteAccess", "HasTransferAccess", "HasAllAccess" }) existing.put(field, false);
            existing.put("MaxAccessLevel", "None");
        }
    }
}

namespace Apex.System
{
    internal static partial class FieldConstraints
    {
        private static readonly global::System.Text.RegularExpressions.Regex EmailShape = new(@"^[^@\s]+@[^@\s.]+(\.[^@\s.]+)+$", global::System.Text.RegularExpressions.RegexOptions.Compiled);

        internal static Database.Error InvalidStandardEmail(SObject record, bool inserting)
        {
            if (record.ApiName is not ("Contact" or "Lead" or "User") || record.GetStoredField("Email") is not string text || string.IsNullOrWhiteSpace(text)) return null;
            if (EmailShape.IsMatch(text.Trim()) || Wide23BDml.WasCut(text)) return null;
            if (!inserting && Equals(CorpusApiRuntime.Stored(record.Id)?.GetStoredField("Email"), text)) return null;
            return Error(StatusCode.INVALID_EMAIL_ADDRESS, "Email: invalid email address: " + text, "Email");
        }

        // Email fields reject values that are not addresses.
        private static Database.Error InvalidEmail(DescribeFieldResult field, object value, SObject prior)
        {
            if (value is not string text || field.getType() != DisplayType.EMAIL || EmailShape.IsMatch(text.Trim()) || Wide23BDml.WasCut(text)) return null;
            if (prior != null && Equals(prior.GetStoredField(field.getName()), text)) return null;
            return Error(StatusCode.INVALID_EMAIL_ADDRESS, field.getLabel() + ": invalid email address: " + text, field.getName());
        }
    }
}

namespace Apex.System
{
    public partial class Database
    {
        // A partial delete reports ids that match no record and deletes the rest.
        private static List<DeleteResult> DeleteKnown(List<ID> ids, List<SObject> records)
        {
            if (CorpusApiRuntime.IsDeletedHandler == null) return null;
            for (var i = 0; i < records.Count; i++) if (records[i] == null && ids[i] == null) return null;
            if (!records.Any(r => r == null)) return null;
            var known = new List<SObject>(records.Where(r => r != null));
            var deleted = known.Count == 0 ? new List<DeleteResult>() : delete(known, false);
            var merged = new List<DeleteResult>();
            var cursor = 0;
            for (var i = 0; i < records.Count; i++)
            {
                if (records[i] != null) { merged.add(deleted.get(cursor++)); continue; }
                var failed = new DeleteResult { success = false };
                failed.errors.add(new Error { statusCode = "INVALID_CROSS_REFERENCE_KEY", message = "invalid cross reference id" });
                merged.add(failed);
            }
            return merged;
        }
    }
}
