using System.Xml.Linq;

namespace Apex.System;

// List views, reports and layouts read from project metadata.
public static class SetupMetadata
{
    internal sealed record Entry(string Kind, string Owner, string Name, XElement Xml);

    private static readonly SortedDictionary<string, Entry> Entries = new(StringComparer.OrdinalIgnoreCase);

    public static void Register(string kind, string owner, string name, string xml)
    {
        try { Entries[kind + ":" + owner + ":" + name] = new Entry(kind, owner, Uri.UnescapeDataString(name), XDocument.Parse(xml).Root); }
        catch (global::System.Xml.XmlException) { }
    }

    internal static IEnumerable<Entry> Of(string kind) => Entries.Values.Where(e => e.Kind == kind);
    internal static string Text(XElement e, string name) => e?.Elements().FirstOrDefault(c => c.Name.LocalName == name)?.Value.Trim();
    internal static IEnumerable<XElement> All(XElement e, string name) => e?.Elements().Where(c => c.Name.LocalName == name) ?? Enumerable.Empty<XElement>();
    internal static ID IdOf(string type, int n) => ID.valueOf(SchemaCatalog.GetType(type).getKeyPrefix() + "MDT" + n.ToString("000000000"));

    internal static void Prepare(string soql)
    {
        if (Entries.Count == 0) return;
        if (soql.IndexOf("ListView", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("Report", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("NamedCredential", StringComparison.OrdinalIgnoreCase) < 0 && soql.IndexOf("Folder", StringComparison.OrdinalIgnoreCase) < 0) return;
        var type = DataCompatRuntime.FromObject(soql);
        if (string.Equals(type, "Folder", StringComparison.OrdinalIgnoreCase)) Seed("Folder");
        if (string.Equals(type, "NamedCredential", StringComparison.OrdinalIgnoreCase)) Seed("NamedCredential");
        if (string.Equals(type, "ListView", StringComparison.OrdinalIgnoreCase)) Seed("ListView");
        else if (string.Equals(type, "Report", StringComparison.OrdinalIgnoreCase)) Seed("Report");
    }

    private static void Seed(string type)
    {
        if (CorpusApiRuntime.All(type).Any()) return;
        var n = 0;
        foreach (var e in Of(type))
        {
            var row = SchemaCatalog.NewSObject(type);
            row.Id = IdOf(type, ++n);
            row.put("DeveloperName", e.Name);
            if (type == "ListView")
            {
                row.put("Name", Text(e.Xml, "label") ?? e.Name);
                row.put("SobjectType", e.Owner);
                row.put("IsSoqlCompatible", true);
            }
            else if (type == "Folder")
            {
                row.put("Name", Text(e.Xml, "name") ?? e.Name);
                row.put("Type", "Report");
            }
            else if (type == "NamedCredential")
            {
                row.put("MasterLabel", Text(e.Xml, "label") ?? e.Name);
                row.put("Endpoint", Text(e.Xml, "endpoint"));
                row.put("PrincipalType", Text(e.Xml, "principalType"));
            }
            else
            {
                row.put("Name", Text(e.Xml, "name") ?? e.Name);
                row.put("FolderName", e.Owner);
                var folder = Of("Folder").Select((f, i) => (f, i)).FirstOrDefault(p => string.Equals(p.f.Name, e.Owner, StringComparison.OrdinalIgnoreCase));
                if (folder.f != null)
                {
                    row.put("FolderName", Text(folder.f.Xml, "name") ?? e.Owner);
                    row.put("OwnerId", IdOf("Folder", folder.i + 1));
                }
                row.put("Format", Text(e.Xml, "format"));
                row.put("Description", Text(e.Xml, "description"));
                row.put("ReportTypeApiName", Text(e.Xml, "reportType"));
            }
            LocalDatabase.StoreHandler(row);
        }
    }
}

// The Apex Metadata namespace. C# forbids a nested type named like its container.
public static partial class Metadata
{
    public enum MetadataType { CustomMetadata, Layout }
    public enum DeployStatus { Canceled, Canceling, Failed, Finalizing, FinalizingFailed, InProgress, Pending, Succeeded, SucceededPartial }
    public enum StatusCode { INTERNAL_ERROR, UNKNOWN_EXCEPTION, INVALID_CROSS_REFERENCE_KEY, DUPLICATE_VALUE, FIELD_INTEGRITY_EXCEPTION, REQUIRED_FIELD_MISSING, INSUFFICIENT_ACCESS_OR_READONLY }
    public enum SortOrder { Asc_x, Desc_x }
    public enum PlatformActionTypeEnum { ActionLink, CustomButton, InvocableAction, ProductivityAction, QuickAction, StandardButton }
    public enum PlatformActionListContextEnum { Assistant, BannerPhotoAction, Chatter, Dockable, FeedElement, Flexipage, Global, ListView, ListViewDefinition, ListViewRecord, Lookup, MetadataExplorer, MruList, MruRow, ObjectHomeChart, Photo, Record, RecordEdit, RelatedList, RelatedListRecord }

    public abstract class MetadataComponent { public string FullName { get => fullName; set => fullName = value; } public string fullName { get; set; } }

    public class CustomMetadata : MetadataComponent
    {
        public string Label { get => label; set => label = value; }
        public string label { get; set; }
        public string description { get; set; }
        public bool protected_x { get; set; }
        public List<CustomMetadataValue> values { get; set; } = new();
    }

    public class CustomMetadataValue { public string Field { get => @field; set => @field = value; } public object Value { get => value; set => this.value = value; } public string field { get; set; } public object value { get; set; } }

    public class Layout : MetadataComponent
    {
        public bool emailDefault { get; set; }
        public bool headersPersonalToIndividual { get; set; }
        public List<string> multilineLayoutFields { get; set; } = new();
        public QuickActionList quickActionList { get; set; }
        public RelatedContent relatedContent { get; set; }
        public List<string> relatedObjects { get; set; } = new();
        public bool runAssignmentRulesDefault { get; set; }
        public bool showEmailCheckbox { get; set; }
        public bool showHighlightsPanel { get; set; }
        public bool showInteractionLogPanel { get; set; }
        public bool showKnowledgeComponent { get; set; }
        public bool showRunAssignmentRulesCheckbox { get; set; }
        public bool showSolutionSection { get; set; }
        public bool showSubmitAndAttachButton { get; set; }
        public SummaryLayout summaryLayout { get; set; }
        public MiniLayout miniLayout { get; set; }
        public List<string> customButtons { get; set; } = new();
        public List<string> excludeButtons { get; set; } = new();
        public List<LayoutSection> layoutSections { get; set; } = new();
        public PlatformActionList platformActionList { get; set; }
        public List<RelatedListItem> relatedLists { get; set; } = new();
    }

    public class LayoutSection
    {
        public LayoutSectionStyle style { get; set; }
        public string label { get; set; }
        public bool customLabel { get; set; }
        public bool detailHeading { get; set; }
        public bool editHeading { get; set; }
        public List<LayoutColumn> layoutColumns { get; set; } = new();
    }

    public class LayoutColumn { public string reserved { get; set; } public List<LayoutItem> layoutItems { get; set; } = new(); }
    public class LayoutItem { public UiBehavior behavior { get; set; } public string page_x { get; set; } public int height { get; set; } public int width { get; set; } public bool showLabel { get; set; } public bool showScrollbars { get; set; } public string scontrol { get; set; } public string component { get; set; } public string field { get; set; } public string customLabel { get; set; } public bool emptySpace { get; set; } }

    public class PlatformActionList
    {
        public PlatformActionListContextEnum actionListContext { get; set; }
        public string relatedSourceEntity { get; set; }
        public List<PlatformActionListItem> platformActionListItems { get; set; } = new();
    }

    public class PlatformActionListItem
    {
        public string actionName { get; set; }
        public PlatformActionTypeEnum actionType { get; set; }
        public int sortOrder { get; set; }
        public string subtype { get; set; }
    }

    public class RelatedListItem
    {
        public string relatedList { get; set; }
        public List<string> fields { get; set; } = new();
        public List<string> customButtons { get; set; } = new();
        public List<string> excludeButtons { get; set; } = new();
        public string sortField { get; set; }
        public SortOrder sortOrder { get; set; }
    }

    public class DeployContainer
    {
        private readonly List<MetadataComponent> items = new();
        public void addMetadata(MetadataComponent md) => items.add(md);
        public List<MetadataComponent> getMetadata() => new(items);
        public bool removeMetadata(MetadataComponent md) => items.Remove(md);
        public bool removeMetadataByFullName(string fullName) => items.RemoveAll(i => i.fullName == fullName) > 0;
    }

    public class DeployResult
    {
        public bool ignoreWarnings { get; set; }
        public Datetime lastModifiedDate { get; set; }
        public int numberTestErrors { get; set; }
        public int numberTestsCompleted { get; set; }
        public int numberTestsTotal { get; set; }
        public bool rollbackOnError { get; set; }
        public bool runTestsEnabled { get; set; }
        public Datetime startDate { get; set; }
        public string stateDetail { get; set; }
        public ID id { get; set; }
        public bool success { get; set; }
        public bool done { get; set; }
        public bool checkOnly { get; set; }
        public string createdBy { get; set; }
        public string createdByName { get; set; }
        public Datetime createdDate { get; set; }
        public Datetime completedDate { get; set; }
        public string errorMessage { get; set; }
        public StatusCode errorStatusCode { get; set; }
        public DeployStatus status { get; set; }
        public int numberComponentErrors { get; set; }
        public int numberComponentsDeployed { get; set; }
        public int numberComponentsTotal { get; set; }
        public DeployDetails details { get; set; }
    }

    public class DeployDetails
    {
        public List<DeployMessage> componentFailures { get; set; } = new();
        public List<DeployMessage> componentSuccesses { get; set; } = new();
    }

    public class DeployMessage
    {
        public bool changed { get; set; }
        public int columnNumber { get; set; }
        public bool created { get; set; }
        public Datetime createdDate { get; set; }
        public bool deleted { get; set; }
        public ID id { get; set; }
        public int lineNumber { get; set; }
        public DeployProblemType problemType { get; set; }
        public string fullName { get; set; }
        public string fileName { get; set; }
        public string componentType { get; set; }
        public string problem { get; set; }
        public bool success { get; set; }
    }

    public interface DeployCallback { void handleResult(DeployResult result, DeployCallbackContext context); }

    public class DeployCallbackContext { public virtual ID getCallbackJobId() => null; }

    public static class Operations
    {
        public static ID enqueueDeployment(DeployContainer container, DeployCallback callback) =>
            throw new AsyncException("Metadata cannot be deployed from within a test");

        public static List<MetadataComponent> retrieve(MetadataType type, List<string> fullNames)
        {
            var found = new List<MetadataComponent>();
            foreach (var name in fullNames)
            {
                if (type == MetadataType.Layout)
                {
                    var entry = SetupMetadata.Of("Layout").FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
                    if (entry != null) found.add(ReadLayout(entry));
                }
                else
                {
                    var parts = name.Split('.');
                    if (parts.Length != 2 || !SchemaCatalog.Contains(parts[0] + "__mdt")) continue;
                    var row = ConfigCompat.FindMetadata<SObject>(parts[0] + "__mdt", parts[1]);
                    if (row == null) continue;
                    var md = new CustomMetadata { fullName = name, label = row.get("MasterLabel") as string };
                    foreach (var pair in row.getPopulatedFieldsAsMap())
                        if (pair.Key.EndsWith("__c", StringComparison.OrdinalIgnoreCase)) md.values.add(new CustomMetadataValue { field = pair.Key, value = pair.Value });
                    found.add(md);
                }
            }
            return found;
        }

        private static List<string> Texts(XElement e, string name) => new(SetupMetadata.All(e, name).Select(c => c.Value.Trim()));
        private static int Num(XElement e, string name) => int.TryParse(SetupMetadata.Text(e, name), out var n) ? n : 0;
        private static bool Flag(XElement e, string name) => SetupMetadata.Text(e, name) == "true";
        private static T Pick<T>(string text) where T : struct => Enum.TryParse<T>(text, true, out var v) || Enum.TryParse<T>(text + "_x", true, out v) ? v : default;

        private static Layout ReadLayout(SetupMetadata.Entry entry)
        {
            var x = entry.Xml;
            var layout = new Layout { fullName = entry.Name, customButtons = Texts(x, "customButtons"), excludeButtons = Texts(x, "excludeButtons") };
            layout.emailDefault = Flag(x, "emailDefault");
            layout.relatedObjects = Texts(x, "relatedObjects");
            layout.runAssignmentRulesDefault = Flag(x, "runAssignmentRulesDefault");
            layout.showEmailCheckbox = Flag(x, "showEmailCheckbox");
            layout.showHighlightsPanel = Flag(x, "showHighlightsPanel");
            layout.showInteractionLogPanel = Flag(x, "showInteractionLogPanel");
            layout.showRunAssignmentRulesCheckbox = Flag(x, "showRunAssignmentRulesCheckbox");
            layout.showSubmitAndAttachButton = Flag(x, "showSubmitAndAttachButton");
            if (SetupMetadata.All(x, "quickActionList").FirstOrDefault() is { } quick)
                layout.quickActionList = new QuickActionList { quickActionListItems = new(SetupMetadata.All(quick, "quickActionListItems").Select(q => new QuickActionListItem { quickActionName = SetupMetadata.Text(q, "quickActionName") })) };
            if (SetupMetadata.All(x, "miniLayout").FirstOrDefault() is { } mini)
                layout.miniLayout = new MiniLayout { fields = Texts(mini, "fields") };
            foreach (var s in SetupMetadata.All(x, "layoutSections"))
            {
                var section = new LayoutSection { label = SetupMetadata.Text(s, "label"), customLabel = Flag(s, "customLabel"), detailHeading = Flag(s, "detailHeading"), editHeading = Flag(s, "editHeading"), style = Pick<LayoutSectionStyle>(SetupMetadata.Text(s, "style")) };
                foreach (var c in SetupMetadata.All(s, "layoutColumns"))
                    section.layoutColumns.add(new LayoutColumn { reserved = SetupMetadata.Text(c, "reserved"), layoutItems = new(SetupMetadata.All(c, "layoutItems").Select(i => new LayoutItem { field = SetupMetadata.Text(i, "field"), customLabel = SetupMetadata.Text(i, "customLabel"), emptySpace = Flag(i, "emptySpace"), behavior = Pick<UiBehavior>(SetupMetadata.Text(i, "behavior")), page_x = SetupMetadata.Text(i, "page"), height = Num(i, "height"), width = Num(i, "width"), showLabel = Flag(i, "showLabel"), showScrollbars = Flag(i, "showScrollbars"), scontrol = SetupMetadata.Text(i, "scontrol"), component = SetupMetadata.Text(i, "component") })) });
                layout.layoutSections.add(section);
            }
            if (SetupMetadata.All(x, "platformActionList").FirstOrDefault() is { } actions)
            {
                layout.platformActionList = new PlatformActionList { actionListContext = Pick<PlatformActionListContextEnum>(SetupMetadata.Text(actions, "actionListContext")), relatedSourceEntity = SetupMetadata.Text(actions, "relatedSourceEntity") };
                foreach (var a in SetupMetadata.All(actions, "platformActionListItems"))
                    layout.platformActionList.platformActionListItems.add(new PlatformActionListItem { actionName = SetupMetadata.Text(a, "actionName"), actionType = Pick<PlatformActionTypeEnum>(SetupMetadata.Text(a, "actionType")), sortOrder = int.TryParse(SetupMetadata.Text(a, "sortOrder"), out var o) ? o : 0, subtype = SetupMetadata.Text(a, "subtype") });
            }
            foreach (var r in SetupMetadata.All(x, "relatedLists"))
                layout.relatedLists.add(new RelatedListItem { relatedList = SetupMetadata.Text(r, "relatedList"), fields = Texts(r, "fields"), customButtons = Texts(r, "customButtons"), excludeButtons = Texts(r, "excludeButtons"), sortField = SetupMetadata.Text(r, "sortField"), sortOrder = Pick<SortOrder>(SetupMetadata.Text(r, "sortOrder")) });
            return layout;
        }
    }
}
