namespace Apex.System;

public static partial class ApexPages
{
    private static readonly List<Message> Messages = new();

    public static PageReference currentPage() => CurrentPage ??= new PageReference((string)null);
    public static PageReference CurrentPage { get; set; }

    public static void addMessage(Message message)
    {
        if (message == null) throw new NullPointerException("Argument 1 cannot be null");
        if (!Messages.Any(m => m.getSummary() == message.getSummary())) Messages.add(message);
    }

    public static void addMessages(global::System.Exception ex)
    {
        if (ex == null) throw new NullPointerException("Argument 1 cannot be null");
        Wide17CCompat.AddMessages(ex);
    }

    public static List<Message> getMessages() => Messages.clone();
    public static bool hasMessages() => Messages.Count > 0;
    public static bool hasMessages(Severity severity) => Messages.Any(message => message.getSeverity() == severity);

    public static void ResetState()
    {
        Messages.clear();
        CurrentPage = null;
        Continuation.ResetLabels();
    }

    public enum Severity { FATAL, ERROR, WARNING, INFO, CONFIRM }

    public class Message
    {
        private readonly Severity severity;
        private readonly string summary;
        private readonly string detail;
        private readonly string componentLabel;

        public Message(Severity severity, string summary) : this(severity, summary, summary, null) { }
        public Message(Severity severity, string summary, string detail) : this(severity, summary, detail, null) { }
        public Message(Severity severity, string summary, string detail, string id)
        {
            this.severity = severity;
            this.summary = Wide9MCompat.Arg(summary, 2);
            this.detail = Wide9MCompat.Arg(detail, 3);
            componentLabel = id;
        }

        public Severity getSeverity() => severity;
        public string getSummary() => summary;
        public string getDetail() => detail;
        public string getComponentLabel() => componentLabel;
        public override string ToString() => "ApexPages.Message[\"" + summary + "\"]";
    }

    public class StandardController : Apex.System.StandardController
    {
        public StandardController(SObject record) : base(record) { }
    }

    public partial class StandardSetController
    {
        private readonly List<SObject> records;
        private List<SObject> selected = new();
        private Dictionary<SObject, Map<string, object>> originals = new(ReferenceEqualityComparer.Instance);
        private readonly string apiName;
        private SObject prototype;
        private int pageSize = 20;
        private int pageNumber = 1;

        public StandardSetController(IEnumerable<SObject> records)
        {
            if (records == null) throw new NullPointerException("Argument 1 cannot be null");
            this.records = new List<SObject>(records);
            apiName = this.records.FirstOrDefault(row => row != null)?.ApiName ?? ElementTypeName(records);
            TakeSnapshot();
        }

        public StandardSetController(Database.QueryLocator queryLocator)
            : this((IEnumerable<SObject>)(queryLocator ?? throw new NullPointerException("Argument 1 cannot be null")).records())
        {
            fromLocator = true;
            if (apiName == null)
            {
                var match = global::System.Text.RegularExpressions.Regex.Match(queryLocator.Query ?? string.Empty,
                    @"\bfrom\s+(\w+)", global::System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                if (match.Success && SchemaCatalog.Contains(match.Groups[1].Value))
                {
                    apiName = SchemaCatalog.GetType(match.Groups[1].Value).getDescribe().getName();
                }
            }
        }

        public List<SObject> getRecords() => Page();
        public List<SObject> getSelected() => selected.clone();
        public void setSelected(IEnumerable<SObject> selectedRecords) => selected = new List<SObject>(Wide9MCompat.Arg(selectedRecords, 1));

        public int getPageSize() => pageSize;
        public void setPageSize(int pageSize)
        {
            pageSize = global::System.Math.Max(1, pageSize);
            if (pageSize != this.pageSize) { Unmodified(); pageNumber = 1; Moved(); }
            this.pageSize = pageSize;
        }

        public int getPageNumber() => pageNumber;
        public void setPageNumber(int pageNumber)
        {
            var target = pageNumber < 1 || pageNumber > LastPage() ? 1 : pageNumber;
            var moved = target != this.pageNumber;
            if (moved) Unmodified();
            this.pageNumber = target;
            if (moved) Moved();
        }
        public bool getCompleteResult() => true;
        public int getResultSize() { Load(); return records.Count; }
        public bool getHasNext() { Load(); return pageNumber < LastPage(); }
        public bool getHasPrevious() { Load(); return pageNumber > 1; }
        public void first() { Unmodified(); pageNumber = 1; }
        public void last() { Unmodified(); pageNumber = LastPage(); Moved(); }
        public void next() { if (getHasNext()) { Unmodified(); pageNumber++; Moved(); } }
        public void previous() { if (getHasPrevious()) { Unmodified(); pageNumber--; Moved(); } }

        public SObject getRecord() => prototype ??= NewPrototype();

        public PageReference save()
        {
            var massChanges = prototype?.getPopulatedFieldsAsMap()
                .Where(pair => pair.Value != null && !string.Equals(pair.Key, "Id", StringComparison.OrdinalIgnoreCase))
                .ToList() ?? new global::System.Collections.Generic.List<KeyValuePair<string, object>>();
            var changed = new List<SObject>();
            var seen = new HashSet<SObject>(ReferenceEqualityComparer.Instance);
            if (massChanges.Count > 0)
            {
                foreach (var row in selected)
                {
                    var target = Find(row) ?? row;
                    foreach (var pair in massChanges) target.put(pair.Key, pair.Value);
                    if (seen.Add(target)) changed.add(target);
                }
            }

            foreach (var row in records)
            {
                if (row != null && (row.Id == null || IsChanged(row)) && seen.Add(row)) changed.add(row);
            }

            var inserts = new List<SObject>(changed.Where(row => row.Id == null));
            var updates = new List<SObject>(changed.Where(row => row.Id != null));
            if (changed.Count > 0)
            {
                var savepoint = inserts.Count > 0 && updates.Count > 0 ? Database.InternalSavepoint() : null;
                var saved = (inserts.Count == 0 || ControllerDml.Try(() => Database.insert(inserts, true), inserts))
                    && (updates.Count == 0 || ControllerDml.Try(() => Database.update(updates, true), updates));
                if (!saved)
                {
                    if (savepoint != null)
                    {
                        Database.InternalRollback(savepoint);
                        foreach (var row in inserts) row.Id = null;
                    }

                    return null;
                }

                TakeSnapshot();
                prototype = null;
                if (inserts.Count > 0 && inserts[0].Id != null) return Wide9MCompat.Redirect("/" + inserts[0].Id.to15());
            }

            return Wide9MCompat.Redirect("/home/home.jsp");
        }

        public PageReference cancel()
        {
            prototype = null;
            return Wide9MCompat.Redirect("/home/home.jsp");
        }

        private int LastPage() => records.Count == 0 ? 1 : ((records.Count - 1) / pageSize) + 1;

        private SObject NewPrototype() => apiName == null ? new SObject() : SchemaCatalog.NewSObject(apiName);

        private SObject Find(SObject row) =>
            row?.Id == null ? row : records.FirstOrDefault(candidate => candidate != null && candidate.Id == row.Id);

        private void TakeSnapshot()
        {
            originals = new Dictionary<SObject, Map<string, object>>(ReferenceEqualityComparer.Instance);
            foreach (var row in records)
            {
                if (row != null) originals[row] = row.getPopulatedFieldsAsMap();
            }
        }

        private bool IsChanged(SObject row)
        {
            if (!originals.TryGetValue(row, out var snapshot)) return true;
            var current = row.getPopulatedFieldsAsMap();
            if (current.Count != snapshot.Count) return true;
            foreach (var pair in current)
            {
                if (!snapshot.TryGetValue(pair.Key, out var before) || !Equals(before, pair.Value)) return true;
            }

            return false;
        }

        private static string ElementTypeName(IEnumerable<SObject> source)
        {
            var type = source.GetType();
            var element = type.IsGenericType ? type.GetGenericArguments()[0] : type.GetElementType();
            return element != null && element != typeof(SObject) && SchemaCatalog.Contains(element.Name) ? element.Name : null;
        }
    }
}

public class StandardController
{
    private readonly SObject record;
    private Map<string, object> snapshot;
    private string deleted;

    public StandardController(SObject record)
    {
        this.record = record ?? throw new NullPointerException("Argument cannot be null");
        snapshot = record?.getPopulatedFieldsAsMap();
    }

    public ID getId() => record?.Id?.AsShort();
    public SObject getRecord() => record;

    public PageReference save()
    {
        var rows = new[] { record };
        var saved = ControllerDml.Try(() => new[]
        {
            record?.Id == null ? Database.insert(record, true) : Database.update(record, true)
        }, rows);
        if (!saved) return null;
        snapshot = record.getPopulatedFieldsAsMap();
        return view();
    }

    public PageReference view() => Wide9MCompat.Redirect(record?.Id == null ? null : "/" + record.Id.to15());
    public PageReference cancel() => record?.Id == null ? Wide9MCompat.Redirect("/home/home.jsp") : view();

    public PageReference edit()
    {
        if (record?.Id == null) throw new UnexpectedException("You cannot call edit() on a null object");
        var id = record.Id.to15();
        return Wide9MCompat.Redirect("/" + id + "/e?retURL=" + UrlCodec.Encode("/" + id, "UTF-8"));
    }

    public PageReference delete()
    {
        if (record?.Id == null) return Wide9MCompat.Redirect("/setup/own/deleteredirect.jsp?retURL=" + UrlCodec.Encode("/home/home.jsp", "UTF-8"));
        var id = record.Id.to15();
        if (deleted != id && !ControllerDml.Try(() => new Database.SaveResult[] { Database.delete(record, true) }, new[] { record })) return null;
        deleted = id;
        return Wide9MCompat.Redirect("/setup/own/deleteredirect.jsp?delID=" + id + "&retURL=" + UrlCodec.Encode("/" + id.Substring(0, 3) + "/o", "UTF-8"));
    }

    public void reset()
    {
        if (record == null) return;
        ControllerDml.Restore(record, snapshot);
        var stored = record.Id == null ? null : LocalDatabase.GetById(record.Id);
        if (stored == null) return;
        foreach (var field in snapshot.Keys)
        {
            if (stored.isSet(field)) record.put(field, stored.GetStoredField(field));
        }
    }

    public void addFields(IEnumerable<string> fieldNames)
    {
        if (record == null || fieldNames == null) return;
        var stored = record.Id == null ? null : LocalDatabase.GetById(record.Id);
        foreach (var field in fieldNames)
        {
            if (string.IsNullOrWhiteSpace(field)) continue;
            var dot = field.IndexOf('.');
            if (dot > 0)
            {
                var relationship = field.Substring(0, dot);
                if (stored == null) continue;
                var lookup = relationship.EndsWith("__r", StringComparison.OrdinalIgnoreCase)
                    ? relationship.Substring(0, relationship.Length - 3) + "__c"
                    : relationship + "Id";
                LoadField(stored, lookup);
                var parent = record.getSObject(relationship);
                if (parent != null) record.putSObject(relationship, parent);
                continue;
            }

            if (stored != null) LoadField(stored, field);
        }
    }

    private void LoadField(SObject stored, string field)
    {
        if (record.isSet(field)) return;
        var key = stored.getPopulatedFieldsAsMap().Keys
            .FirstOrDefault(name => string.Equals(name, field, StringComparison.OrdinalIgnoreCase)) ?? field;
        var value = stored.GetStoredField(key);
        record.put(key, value);
        snapshot[key] = value;
    }
}

internal static class ControllerDml
{
    public static bool Try(Func<IEnumerable<Database.SaveResult>> operation, IEnumerable<SObject> rows)
    {
        var list = rows.Where(row => row != null).ToList();
        var preexisting = list.ToDictionary(row => row, row => row.getErrors().Select(e => e.getMessage()).ToList(), (IEqualityComparer<SObject>)ReferenceEqualityComparer.Instance);
        try
        {
            var failures = (operation() ?? Array.Empty<Database.SaveResult>()).Where(result => result != null && !result.isSuccess()).ToList();
            foreach (var failure in failures)
            {
                var errors = failure.getErrors();
                if (errors.Count == 0) ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, "DML operation failed"));
                foreach (var error in errors) Wide17CCompat.AddError(list.FirstOrDefault()?.ApiName, error);
            }

            return failures.Count == 0;
        }
        catch (global::System.Exception ex) when (ex is not (AssertException or LimitException))
        {
            var messages = new global::System.Collections.Generic.List<string>();
            foreach (var row in list)
            {
                var added = row.getErrors().Select(e => e.getMessage()).Skip(preexisting[row].Count).ToList();
                if (added.Count == 0) continue;
                messages.AddRange(added);
                // Drop trigger errors so the same record can be saved again.
                row.clearErrors();
                foreach (var error in preexisting[row]) row.addError(error);
            }

            if (ex is DmlException dml) dml.TagRows(new List<SObject>(list));
            if (messages.Count == 0) ApexPages.addMessages(ex);
            foreach (var message in messages) ApexPages.addMessage(new ApexPages.Message(ApexPages.Severity.ERROR, message));
            return false;
        }
    }

    public static void Restore(SObject row, Map<string, object> snapshot)
    {
        row.clear();
        foreach (var pair in snapshot) row.put(pair.Key, pair.Value);
    }
}

public partial class PageReference
{
    private readonly string baseUrl;
    private readonly Map<string, string> parameters = Map<string, string>.caseInsensitive<string>();
    private readonly Map<string, string> headers = Map<string, string>.caseInsensitive<string>();
    private readonly Map<string, Cookie> cookies = new();
    private string anchor;
    private bool redirect;

    public PageReference(string url)
    {
        baseUrl = url;
        redirect = Wide17CCompat.DefaultRedirect(url);
        if (url != null)
        {
            var hash = url.IndexOf('#');
            if (hash >= 0)
            {
                anchor = url.Substring(hash + 1);
                baseUrl = url.Substring(0, hash);
            }

            var question = baseUrl.IndexOf('?');
            if (question >= 0)
            {
                var seen = new HashSet<string>();
                try
                {
                    foreach (var part in baseUrl.Substring(question + 1).Split('&', StringSplitOptions.RemoveEmptyEntries))
                    {
                        var equals = part.IndexOf('=');
                        if (equals <= 0) continue;
                        var key = UrlCodec.Decode(part.Substring(0, equals), "UTF-8");
                        var value = UrlCodec.Decode(part.Substring(equals + 1), "UTF-8");
                        if (seen.Add(key)) parameters.put(key, value);
                    }
                }
                catch (StringException) { parameters.clear(); }

                baseUrl = baseUrl.Substring(0, question);
            }
        }
    }

    public PageReference(SObject record) : this("/" + record?.Id) { }

    public string getUrl()
    {
        if (baseUrl == null) return null;
        var url = new StringBuilder(baseUrl);
        var separator = '?';
        foreach (var pair in parameters.Where(p => p.Value != null).OrderBy(p => p.Key, StringComparer.OrdinalIgnoreCase))
        {
            url.Append(separator).Append(UrlCodec.Encode(pair.Key, "UTF-8")).Append('=').Append(UrlCodec.Encode(pair.Value, "UTF-8"));
            separator = '&';
        }

        if (!string.IsNullOrEmpty(anchor)) url.Append('#').Append(anchor);
        return url.ToString();
    }

    public Map<string, string> getParameters() => parameters;
    public Map<string, string> getHeaders() => headers;
    public bool getRedirect() => redirect;
    public PageReference setRedirect(bool redirect) { this.redirect = redirect; return this; }
    public string getAnchor() => anchor;
    public PageReference setAnchor(string anchor) { this.anchor = Wide9MCompat.Arg(anchor, 1); return this; }
    public Blob getContent() => Blob.valueOf(string.Empty);
    public Blob getContentAsPDF() => Blob.valueOf("%PDF-1.4\n%%EOF\n");
    public Map<string, Cookie> getCookies() => cookies;

    public void setCookies(IEnumerable<Cookie> cookies)
    {
        if (cookies == null) return;
        foreach (var cookie in cookies)
        {
            if (cookie != null) this.cookies.put(cookie.getName(), cookie);
        }
    }

    public override string ToString() => "System.PageReference[" + (getUrl() ?? "null") + "]";
}

public partial class Cookie
{
    private readonly string name;
    private readonly string value;
    private readonly string path;
    private readonly int maxAge;
    private readonly bool secure;
    private readonly string sameSite;
    private readonly bool httpOnly;

    public Cookie(string name, string value, string path, int maxAge, bool secure)
        : this(name, value, path, maxAge, secure, null, false) { }
    public Cookie(string name, string value, string path, int maxAge, bool secure, string sameSite)
        : this(name, value, path, maxAge, secure, sameSite, false) { }
    public Cookie(string name, string value, string path, int maxAge, bool secure, string sameSite, bool isHttpOnly)
    {
        this.name = Wide9MCompat.Arg(name, 1);
        this.value = value;
        this.path = string.IsNullOrEmpty(path) ? "/" : path;
        this.maxAge = maxAge;
        this.secure = secure;
        this.sameSite = Wide17CCompat.SameSite(sameSite);
        httpOnly = isHttpOnly;
    }

    public string getName() => name;

    public string MxName() => getName();
    public string getValue() => value;
    public string getPath() => path;
    public int getMaxAge() => maxAge;
    public bool isSecure() => secure;
    public string getDomain() => "mock-deploy";
    public string getSameSite() => sameSite;
    public bool isHttpOnly() => httpOnly;
}

public static class Page
{
    private static readonly Map<string, string> Pages = new();
    public static void Register(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            Pages.put(name, "/apex/" + name.ToLowerInvariant());
        }
    }

    // Apex lowercases the page name in the URL of a Page reference.
    public static PageReference get(string name) => new(Pages.containsKey(name) ? Pages.get(name) : "/apex/" + name.ToLowerInvariant());

    public static List<string> RegisteredNames()
    {
        var names = new List<string>();
        foreach (var name in Pages.keySet())
        {
            names.add(name);
        }

        return names;
    }
}
