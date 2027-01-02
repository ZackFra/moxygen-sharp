namespace Apex.System;

public static partial class Metadata
{
    public enum UiBehavior { Edit, Required, Readonly }
    public enum LayoutSectionStyle { TwoColumnsTopToBottom, TwoColumnsLeftToRight, OneColumn, CustomLinks }
    public enum DeployProblemType { Warning, Error, Info }
    public enum SummaryLayoutStyle { Default, QuoteTemplate, DefaultQuoteTemplate, CaseInteraction, QuickActionLayoutLeftRight, QuickActionLayoutTopDown, PathAssistant }

    public class QuickActionList
    {
        public List<QuickActionListItem> quickActionListItems { get; set; } = new();
    }

    public class QuickActionListItem
    {
        public string quickActionName { get; set; }
    }

    public class RelatedContent
    {
        public List<RelatedContentItem> relatedContentItems { get; set; } = new();
    }

    public class RelatedContentItem
    {
        public LayoutItem layoutItem { get; set; }
    }

    public class MiniLayout
    {
        public List<string> fields { get; set; } = new();
        public List<RelatedListItem> relatedLists { get; set; } = new();
    }

    public class SummaryLayout
    {
        public string masterLabel { get; set; }
        public int sizeX { get; set; }
        public int sizeY { get; set; }
        public int sizeZ { get; set; }
        public SummaryLayoutStyle summaryLayoutStyle { get; set; }
        public List<SummaryLayoutItem> summaryLayoutItems { get; set; } = new();
    }

    public class SummaryLayoutItem
    {
        public string customLink { get; set; }
        public string field { get; set; }
        public int posX { get; set; }
        public int posY { get; set; }
        public int posZ { get; set; }
    }
}
