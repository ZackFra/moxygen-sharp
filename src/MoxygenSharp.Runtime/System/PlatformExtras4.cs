namespace Apex.System;

public static partial class Limits
{
    public static int getDatabaseTime() => 0;
    public static int getLimitDatabaseTime() => 120000;
}

public partial class SObject
{
    public void recalculateFormulas() => Formula.recalculateFormulas(new[] { this });
}

// No value is an instance of a static utility class such as System.JSON.
public sealed class ApexStaticCast { }

// `(System.JSON)value` always fails for a non-null value; code reads the type from the message.
public static class ApexJsonCast
{
    public static object Cast(object value) =>
        value == null ? null : throw new TypeException("Invalid conversion from runtime type " + ApexCovariance.RuntimeName(ApexBoxing.Unbox(value)) + " to System.JSON");
}

public partial class Schema
{
    public static List<DescribeTabSetResult> describeTabs() => new();
}

public class DescribeTabSetResult
{
    public string getLabel() => null;
    public string getLogoUrl() => null;
    public string getNamespace() => null;
    public string getTabSetId() => null;
    public List<DescribeTabResult> getTabs() => new();
    public bool isSelected() => false;
}

public class DescribeTabResult
{
    public List<DescribeColorResult> getColors() => new();
    public string getIconUrl() => null;
    public List<DescribeIconResult> getIcons() => new();
    public string getLabel() => null;
    public string getMiniIconUrl() => null;
    public string getSobjectName() => null;
    public string getTabEnumOrId() => null;
    public string getUrl() => null;
    public bool isCustom() => false;
    public bool isMobileReady() => false;
}

public class DescribeIconResult
{
    public string getContentType() => null;
    public int getHeight() => 0;
    public string getTheme() => null;
    public string getUrl() => null;
    public int getWidth() => 0;
}

public class DescribeColorResult
{
    public string getColor() => null;
    public string getContext() => null;
    public string getTheme() => null;
}

public static class QuickAction
{
    public static List<DescribeQuickActionResult> describeQuickActions(List<string> sObjectActions) => new();
    public static List<DescribeAvailableQuickActionResult> describeAvailableQuickActions(string parentType) => new();
    public static QuickActionResult performQuickAction(QuickActionRequest request) => performQuickAction(request, true);
    public static QuickActionResult performQuickAction(QuickActionRequest request, bool allOrNothing) => new() { contextId = request?.contextId };
    public static List<QuickActionResult> performQuickActions(List<QuickActionRequest> requests) => performQuickActions(requests, true);
    public static List<QuickActionResult> performQuickActions(List<QuickActionRequest> requests, bool allOrNothing) =>
        new(requests.Select(r => performQuickAction(r, allOrNothing)));
    public static SObject retrieveQuickActionTemplate(string quickActionName, ID contextId) => null;
    public static List<SObject> retrieveQuickActionTemplates(List<string> quickActionNames, ID contextId) => new();

    public class DescribeAvailableQuickActionResult
    {
        public string actionEnumOrId { get; set; }
        public string label { get; set; }
        public string name { get; set; }
        public string type { get; set; }
        public string getActionEnumOrId() => actionEnumOrId;
        public string getLabel() => label;
        public string getName() => name;
        public string getType() => type;
    }

    public class DescribeQuickActionResult
    {
        public string accessLevelRequired { get; set; }
        public string actionEnumOrId { get; set; }
        public string canvasApplicationId { get; set; }
        public string canvasApplicationName { get; set; }
        public List<DescribeColorResult> colors { get; set; } = new();
        public List<DescribeQuickActionDefaultValue> defaultValues { get; set; } = new();
        public string flowDevName { get; set; }
        public string flowRecordIdVar { get; set; }
        public int? height { get; set; }
        public string iconName { get; set; }
        public string iconUrl { get; set; }
        public List<DescribeIconResult> icons { get; set; } = new();
        public string label { get; set; }
        public string lightningComponentBundleId { get; set; }
        public string lightningComponentBundleName { get; set; }
        public string lightningComponentQualifiedName { get; set; }
        public string lightningWebComponentBundleName { get; set; }
        public string miniIconUrl { get; set; }
        public string name { get; set; }
        public bool showQuickActionLcHeader { get; set; }
        public bool showQuickActionVfHeader { get; set; }
        public string sourceSobjectType { get; set; }
        public string targetParentField { get; set; }
        public string targetRecordTypeId { get; set; }
        public string targetSobjectType { get; set; }
        public string type { get; set; }
        public string visualforcePageName { get; set; }
        public string visualforcePageUrl { get; set; }
        public int? width { get; set; }
        public string getAccessLevelRequired() => accessLevelRequired;
        public string getActionEnumOrId() => actionEnumOrId;
        public string getCanvasApplicationId() => canvasApplicationId;
        public string getCanvasApplicationName() => canvasApplicationName;
        public List<DescribeColorResult> getColors() => colors;
        public List<DescribeQuickActionDefaultValue> getDefaultValues() => defaultValues;
        public string getFlowDevName() => flowDevName;
        public string getFlowRecordIdVar() => flowRecordIdVar;
        public int? getHeight() => height;
        public string getIconName() => iconName;
        public string getIconUrl() => iconUrl;
        public List<DescribeIconResult> getIcons() => icons;
        public string getLabel() => label;
        public string getLightningComponentBundleId() => lightningComponentBundleId;
        public string getLightningComponentBundleName() => lightningComponentBundleName;
        public string getLightningComponentQualifiedName() => lightningComponentQualifiedName;
        public string getLightningWebComponentBundleName() => lightningWebComponentBundleName;
        public string getMiniIconUrl() => miniIconUrl;
        public string getName() => name;
        public bool getShowQuickActionLcHeader() => showQuickActionLcHeader;
        public bool getShowQuickActionVfHeader() => showQuickActionVfHeader;
        public string getSourceSobjectType() => sourceSobjectType;
        public string getTargetParentField() => targetParentField;
        public string getTargetRecordTypeId() => targetRecordTypeId;
        public string getTargetSobjectType() => targetSobjectType;
        public string getType() => type;
        public string getVisualforcePageName() => visualforcePageName;
        public string getVisualforcePageUrl() => visualforcePageUrl;
        public int? getWidth() => width;
    }

    public class DescribeQuickActionDefaultValue
    {
        public string defaultValue { get; set; }
        public string field { get; set; }
        public string getDefaultValue() => defaultValue;
        public string getField() => field;
    }

    public class QuickActionRequest
    {
        public string contextId { get; set; }
        public string quickActionName { get; set; }
        public SObject record { get; set; }
        public string getContextId() => contextId;
        public string getQuickActionName() => quickActionName;
        public SObject getRecord() => record;
        public void setContextId(string value) => contextId = value;
        public void setQuickActionName(string value) => quickActionName = value;
        public void setRecord(SObject value) => record = value;
    }

    public class QuickActionResult
    {
        public string contextId { get; set; }
        public bool created { get; set; }
        public List<Database.Error> errors { get; set; } = new();
        public List<string> ids { get; set; } = new();
        public bool success { get; set; } = true;
        public string successMessage { get; set; }
        public string getContextId() => contextId;
        public List<Database.Error> getErrors() => errors;
        public List<string> getIds() => ids;
        public string getSuccessMessage() => successMessage;
        public bool isCreated() => created;
        public bool isSuccess() => success;
    }
}

// The local runtime has no duplicate rules, so lookups succeed without matches.
public static class Datacloud
{
    public static class FindDuplicates
    {
        public static List<FindDuplicatesResult> findDuplicates(List<SObject> sObjects) => new(sObjects.Select(_ => new FindDuplicatesResult()));
    }

    public static class FindDuplicatesByIds
    {
        public static List<FindDuplicatesResult> findDuplicatesByIds(List<ID> ids) => new(ids.Select(_ => new FindDuplicatesResult()));
    }

    public class FindDuplicatesResult
    {
        public List<DuplicateResult> getDuplicateResults() => new();
        public List<Database.Error> getErrors() => new();
        public bool isSuccess() => true;
    }

    public class DuplicateResult
    {
        public string getDuplicateRule() => null;
        public string getDuplicateRuleEntityType() => null;
        public string getErrorMessage() => null;
        public List<MatchResult> getMatchResults() => new();
        public bool isAllowSave() => true;
    }

    public class MatchResult
    {
        public string getEntityType() => null;
        public List<Database.Error> getErrors() => new();
        public string getMatchEngine() => null;
        public List<MatchRecord> getMatchRecords() => new();
        public string getRule() => null;
        public int getSize() => 0;
        public bool isSuccess() => true;
    }

    public class MatchRecord
    {
        public List<AdditionalInformationMap> getAdditionalInformation() => new();
        public List<FieldDifference> getFieldDiffs() => new();
        public double getMatchConfidence() => 0;
        public SObject getRecord() => null;
    }

    public class AdditionalInformationMap
    {
        public string getName() => null;
        public string getValue() => null;
    }

    public class FieldDifference
    {
        public string getDifference() => null;
        public string getName() => null;
    }
}

public static partial class ApexPages
{
    public class Component
    {
        public List<Component> childComponents { get; set; } = new();
        public Map<string, Component> facets { get; set; } = new();
        public Map<string, string> expressions { get; set; } = new();
        public string id { get; set; }
        public bool rendered { get; set; } = true;
    }
}

// Component.Apex.* dynamic Visualforce components.
public static class VisualforceComponents
{
    public class Standard : ApexPages.Component
    {
        public string style { get; set; }
        public string styleClass { get; set; }
        public string title { get; set; }
        public string dir { get; set; }
        public string lang { get; set; }
        public string layout { get; set; }
        public string accesskey { get; set; }
        public string tabindex { get; set; }
        public string onclick { get; set; }
        public string ondblclick { get; set; }
        public string onkeydown { get; set; }
        public string onkeypress { get; set; }
        public string onkeyup { get; set; }
        public string onmousedown { get; set; }
        public string onmousemove { get; set; }
        public string onmouseout { get; set; }
        public string onmouseover { get; set; }
        public string onmouseup { get; set; }
        public string onfocus { get; set; }
        public string onblur { get; set; }
        public string onchange { get; set; }
        public string onselect { get; set; }
        public string oncomplete { get; set; }
        public string onsubmit { get; set; }
        public string status { get; set; }
        public string reRender { get; set; }
        public string label { get; set; }
        public string subject { get; set; }
        public object value { get; set; }
        public bool escape { get; set; }
        public bool immediate { get; set; }
        public bool disabled { get; set; }
        public bool required { get; set; }
        public bool showHeader { get; set; }
        public bool collapsible { get; set; }
        public object columns { get; set; }
        public object rows { get; set; }
        public object size { get; set; }
        public object width { get; set; }
        public object height { get; set; }
        public string headerClass { get; set; }
        public string footerClass { get; set; }
        public string headerValue { get; set; }
        public string footerValue { get; set; }
        public string name { get; set; }
        public string var { get; set; }
        public string target { get; set; }
        public string targetField { get; set; }
        public string @for { get; set; }
    }

    public class OutputPanel : Standard { }
    public class OutputText : Standard { }
    public class OutputField : Standard { }
    public class OutputLabel : Standard { }
    public class OutputLink : Standard { }
    public class InputField : Standard { }
    public class InputText : Standard { }
    public class InputTextarea : Standard { }
    public class InputHidden : Standard { }
    public class InputCheckbox : Standard { }
    public class InputSecret : Standard { }
    public class InputFile : Standard { }
    public class CommandButton : Standard { }
    public class CommandLink : Standard { }
    public class ActionFunction : Standard { }
    public class ActionStatus : Standard { }
    public class ActionSupport : Standard { }
    public class ActionPoller : Standard { }
    public class ActionRegion : Standard { }
    public class Form : Standard { }
    public class PageBlock : Standard { }
    public class PageBlockSection : Standard { }
    public class PageBlockSectionItem : Standard { }
    public class PageBlockButtons : Standard { }
    public class PageBlockTable : Standard { }
    public class DataTable : Standard { }
    public class DataList : Standard { }
    public class Column : Standard { }
    public class Repeat : Standard { }
    public class Iframe : Standard { }
    public class Image : Standard { }
    public class Include : Standard { }
    public class Detail : Standard { }
    public class RelatedList : Standard { }
    public class PageMessages : Standard { }
    public class PageMessage : Standard { }
    public class Messages : Standard { }
    public class Message : Standard { }
    public class SelectList : Standard { }
    public class SelectOption : Standard { }
    public class SelectRadio : Standard { }
    public class SelectCheckboxes : Standard { }
    public class PanelGrid : Standard { }
    public class PanelGroup : Standard { }
    public class Param : Standard { }
    public class Facet : Standard { }
    public class FieldSetMember : Standard { }
    public class Tab : Standard { }
    public class TabPanel : Standard { }
    public class Toolbar : Standard { }
    public class ToolbarGroup : Standard { }
    public class Variable : Standard { }
    public class SectionHeader : Standard { }
    public class Chart : Standard { }
}

public static class Cases
{
    public static string generateThreadingMessageId(ID caseId) => "<" + caseId + "@threading.salesforce.com>";
    public static ID getCaseIdFromEmailThreadId(string threadId) => Parse(threadId);
    public static ID getCaseIdFromEmailHeaders(List<Messaging.InboundEmail.Header> headers)
    {
        if (headers == null) return null;
        foreach (var h in headers)
            if (h?.value != null && h.value.Contains("@threading.salesforce.com") && Parse(h.value) is { } id) return id;
        return null;
    }

    private static ID Parse(string text)
    {
        var m = global::System.Text.RegularExpressions.Regex.Match(text ?? "", "500[A-Za-z0-9]{12}(?:[A-Za-z0-9]{3})?");
        return m.Success ? ID.valueOf(m.Value) : null;
    }
}
