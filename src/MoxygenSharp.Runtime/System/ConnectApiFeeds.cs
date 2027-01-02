using Apex.System;

namespace ConnectApi;

public enum FeedElementType { Bundle, Clump, FeedItem, Recommendation }
public enum FeedItemVisibilityType { AllUsers, InternalUsers }
public enum MarkupType { Bold, Code, Hyperlink, Italic, ListItem, OrderedList, Paragraph, Strikethrough, Underline, UnorderedList }
public enum FeedType { Bookmarks, Company, DirectMessageDrafts, DirectMessages, Draft, FeedItem, Files, Filter, Groups, Home, Isolated, Moderation, Muted, News, PendingReview, Record, Streams, To, Topics, UserProfile }

public abstract class MessageSegmentInput : Wide18CValue { }
public class TextSegmentInput : MessageSegmentInput { public string text { get; set; } }
public class MentionSegmentInput : MessageSegmentInput { public string id { get; set; } public string username { get; set; } }
public class HashtagSegmentInput : MessageSegmentInput { public string tag { get; set; } }
public class LinkSegmentInput : MessageSegmentInput { public string url { get; set; } }
public class EntityLinkSegmentInput : MessageSegmentInput { public string entityId { get; set; } }
public class InlineImageSegmentInput : MessageSegmentInput { public string altText { get; set; } public string fileId { get; set; } }
public class MarkupBeginSegmentInput : MessageSegmentInput { public string altText { get; set; } public MarkupType markupType { get; set; } public string url { get; set; } }
public class MarkupEndSegmentInput : MessageSegmentInput { public MarkupType markupType { get; set; } }

public class MessageBodyInput : Wide18CValue { public Apex.System.List<MessageSegmentInput> messageSegments { get; set; } = new(); }

public class FileIdInput : Wide18CValue { public string id { get; set; } }
public class FilesCapabilityInput : Wide18CValue { public Apex.System.List<FileIdInput> items { get; set; } = new(); }
public class LinkCapabilityInput : Wide18CValue { public string url { get; set; } public string urlName { get; set; } }
public class FeedElementCapabilitiesInput : Wide18CValue { public FilesCapabilityInput files { get; set; } public LinkCapabilityInput link { get; set; } }

public abstract class FeedElementInput : Wide18CValue
{
    public FeedElementCapabilitiesInput capabilities { get; set; }
    public FeedElementType feedElementType { get; set; }
    public string subjectId { get; set; }
}

public class FeedItemInput : FeedElementInput
{
    public MessageBodyInput body { get; set; }
    public bool isRichText { get; set; }
    public FeedItemVisibilityType visibility { get; set; }
}

public class CommentInput : Wide18CValue { public MessageBodyInput body { get; set; } }
public class FeedBody : Wide18CValue { public string text { get; set; } public bool isRichText { get; set; } }

public class FeedElement : Wide18CValue
{
    public FeedBody body { get; set; }
    public Datetime createdDate { get; set; }
    public FeedElementType feedElementType { get; set; }
    public string id { get; set; }
    public string relativeCreatedDate { get; set; }
    public string url { get; set; }
}

public class FeedItem : FeedElement { public FeedItemVisibilityType visibility { get; set; } }

public class Comment : Wide18CValue
{
    public FeedBody body { get; set; }
    public Datetime createdDate { get; set; }
    public string id { get; set; }
    public string url { get; set; }
}

public partial class BatchInput
{
    internal object input;
    public BatchInput(object input) { this.input = input; }
    public object getInput() => input;
}

public class BatchResult
{
    internal object result;
    public bool isSuccess() => true;
    public object getResult() => result;
    public string getErrorMessage() => null;
}

public static class ChatterFeeds
{
    private static FeedElement testPost;

    public static void setTestPostFeedElement(string communityId, FeedElementInput feedElement, FeedElement result) => testPost = result;

    internal static string Text(MessageBodyInput body) => body?.messageSegments == null ? "" : string.Concat(body.messageSegments.Select(s => s switch
    {
        TextSegmentInput t => t.text,
        HashtagSegmentInput h => "#" + h.tag,
        LinkSegmentInput l => l.url,
        MentionSegmentInput m => "@" + (m.id ?? m.username),
        _ => ""
    }));

    public static FeedElement postFeedElement(string communityId, string subjectId, FeedElementType feedElementType, string text) =>
        postFeedElement(communityId, new FeedItemInput { subjectId = subjectId, feedElementType = feedElementType, body = new MessageBodyInput { messageSegments = new Apex.System.List<MessageSegmentInput> { new TextSegmentInput { text = text } } } });

    public static FeedElement postFeedElement(string communityId, FeedElementInput feedElement)
    {
        if (testPost != null) return testPost;
        var input = feedElement as FeedItemInput;
        var text = Text(input?.body);
        var record = new Apex.SObjects.FeedItem { Body = text, Type = "TextPost" };
        if (feedElement?.subjectId != null && feedElement.subjectId != "me") record.put("ParentId", (ID)feedElement.subjectId);
        else record.put("ParentId", (ID)UserInfo.getUserId());
        Database.SaveResult saved = null;
        Apex.System.StandardRecordDefaults.Lenient(() => saved = Database.insert(record));
        return new FeedItem { id = saved.getId(), body = new FeedBody { text = text, isRichText = input?.isRichText ?? false }, createdDate = Datetime.now(), feedElementType = FeedElementType.FeedItem, visibility = input?.visibility ?? default, url = "/services/data/v60.0/chatter/feed-elements/" + saved.getId() };
    }

    public static Apex.System.List<BatchResult> postFeedElementBatch(string communityId, Apex.System.List<BatchInput> feedElements) =>
        new(feedElements.Select(b => new BatchResult { result = postFeedElement(communityId, (FeedElementInput)b.input) }));

    public static Comment postCommentToFeedElement(string communityId, string feedElementId, string text)
    {
        var record = new Apex.SObjects.FeedComment();
        record.put("FeedItemId", (ID)feedElementId);
        record.put("CommentBody", text);
        Database.SaveResult saved = null;
        Apex.System.StandardRecordDefaults.Lenient(() => saved = Database.insert(record));
        return new Comment { id = saved.getId(), body = new FeedBody { text = text }, createdDate = Datetime.now() };
    }

    public static Comment postCommentToFeedElement(string communityId, string feedElementId, CommentInput comment, BinaryInput feedElementFileUpload) =>
        postCommentToFeedElement(communityId, feedElementId, Text(comment?.body));

    public static void deleteFeedElement(string communityId, string feedElementId) => Database.delete((ID)feedElementId);
}
