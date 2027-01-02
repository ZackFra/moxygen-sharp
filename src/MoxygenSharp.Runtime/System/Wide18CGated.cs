namespace Apex.System
{
    // Standard fields Salesforce exposes only to newer API versions.
    public static partial class SchemaCatalog
    {
        private sealed record Gated(int Since, string Object, string Name, DisplayType Type, string Label, int Length = 0);

        private static readonly Gated[] GatedFields =
        {
            new(65, "ContentDocument", "ContentSizeLong", DisplayType.LONG, "Size"),
            new(66, "ContentVersion", "ContentSizeLong", DisplayType.LONG, "Size"),
            new(66, "ContentDocument", "MalwareScanDate", DisplayType.DATETIME, "Malware Scan Date"),
            new(66, "ContentVersion", "MalwareScanDate", DisplayType.DATETIME, "Malware Scan Date"),
            new(66, "ContentDocument", "MalwareScanStatus", DisplayType.PICKLIST, "Malware Scan Status", 40),
            new(66, "ContentVersion", "MalwareScanStatus", DisplayType.PICKLIST, "Malware Scan Status", 40),
            new(68, "Opportunity", "LastSyncTime", DisplayType.DATETIME, "Last Sync Time"),
            new(68, "OpportunityLineItem", "LastSyncTime", DisplayType.DATETIME, "Last Sync Time"),
            new(68, "Event", "MeetingUrl", DisplayType.URL, "Meeting URL", 2048),
            new(68, "Event", "OrchestratorIdentifier", DisplayType.STRING, "Orchestrator Identifier", 256),
        };

        private static readonly Dictionary<string, StandardFieldDescribe.Entry> Exposed = new(StringComparer.OrdinalIgnoreCase);

        internal static bool IsGated(string o, string f) => Exposed.Count > 0 && Exposed.ContainsKey(o + "." + f);
        internal static StandardFieldDescribe.Entry GatedEntry(string o, string f) => Exposed.Count == 0 ? null : Exposed.GetValueOrDefault(o + "." + f);

        public static void ExposeGatedFields(int version)
        {
            foreach (var g in GatedFields)
            {
                if (g.Since > version || !Types.ContainsKey(g.Object)) continue;
                var def = Field(g.Object, g.Name, g.Type) with { Createable = false, Updateable = false };
                if (g.Name == "MalwareScanStatus")
                    def = def with { PicklistValues = new[] { "NotScanned", "Scheduled", "Clean", "Malicious", "Skipped", "Failed" }, PicklistLabels = new[] { "Not Scanned", "Scheduled", "Clean", "Malicious", "Skipped", "Failed" } };
                Exposed[g.Object + "." + g.Name] = new StandardFieldDescribe.Entry(g.Label, g.Length, 0, g.Type == DisplayType.LONG ? 18 : 0, g.Type.ToString());
                ExtendGenerated(g.Object, def);
            }
        }

        internal static void FillGated(string soql)
        {
            if (Exposed.Count == 0 || soql == null) return;
            if (soql.IndexOf("ContentSizeLong", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("MalwareScan", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("FIELDS", StringComparison.OrdinalIgnoreCase) < 0) return;
            foreach (var o in new[] { "ContentVersion", "ContentDocument" })
            {
                bool size = IsGated(o, "ContentSizeLong"), scan = IsGated(o, "MalwareScanStatus");
                if (!size && !scan) continue;
                foreach (var row in CorpusApiRuntime.All(o))
                {
                    if (size) row.PutInternal("ContentSizeLong", GeneratedFieldAccess.Long(row.GetStoredField("ContentSize")) ?? 0L);
                    if (!scan) continue;
                    row.PutInternal("MalwareScanStatus", "Scheduled");
                    row.PutInternal("MalwareScanDate", row.GetStoredField("ContentModifiedDate") ?? row.GetStoredField("CreatedDate"));
                }
            }
        }
    }
}

namespace Apex.SObjects
{
    using Apex.System;

    public partial class ContentVersion
    {
        public long? ContentSizeLong { get => GeneratedFieldAccess.Long(get("ContentSizeLong")); set => put("ContentSizeLong", value); }
        public Datetime MalwareScanDate { get => GeneratedFieldAccess.Stamp(get("MalwareScanDate")); set => put("MalwareScanDate", value); }
        public string MalwareScanStatus { get => GeneratedFieldAccess.Text(get("MalwareScanStatus")); set => put("MalwareScanStatus", value); }
    }

    public partial class ContentDocument
    {
        public long? ContentSizeLong { get => GeneratedFieldAccess.Long(get("ContentSizeLong")); set => put("ContentSizeLong", value); }
        public Datetime MalwareScanDate { get => GeneratedFieldAccess.Stamp(get("MalwareScanDate")); set => put("MalwareScanDate", value); }
        public string MalwareScanStatus { get => GeneratedFieldAccess.Text(get("MalwareScanStatus")); set => put("MalwareScanStatus", value); }
    }

    public partial class Opportunity
    {
        public Datetime LastSyncTime { get => GeneratedFieldAccess.Stamp(get("LastSyncTime")); set => put("LastSyncTime", value); }
    }

    public partial class OpportunityLineItem
    {
        public Datetime LastSyncTime { get => GeneratedFieldAccess.Stamp(get("LastSyncTime")); set => put("LastSyncTime", value); }
    }

    public partial class Event
    {
        public string MeetingUrl { get => GeneratedFieldAccess.Text(get("MeetingUrl")); set => put("MeetingUrl", value); }
        public string OrchestratorIdentifier { get => GeneratedFieldAccess.Text(get("OrchestratorIdentifier")); set => put("OrchestratorIdentifier", value); }
    }
}
