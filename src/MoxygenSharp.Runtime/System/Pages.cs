namespace Apex.System;



public class StandardController
{
    private readonly SObject record;
    public StandardController(SObject record) { this.record = record; }
    public ID getId() => record?.Id;
    public SObject getRecord() => record;
    public PageReference save()
    {
        if (record?.Id == null) Database.insert(record);
        else Database.update(record);
        return new PageReference("/" + record.Id);
    }
    public PageReference view() => new PageReference("/" + record?.Id);
    public PageReference cancel() => new PageReference("/");
}

public class PageReference
{
    private readonly string url;
    private readonly Map<string, string> parameters = new();

    public PageReference(string url) { this.url = url; }
    public PageReference(SObject record) { url = "/" + record?.Id; }

    public string getUrl() => url;
    public Map<string, string> getParameters() => parameters;
    public PageReference setRedirect(bool redirect) => this;
    public Blob getContent() => Blob.valueOf(string.Empty);
    public Map<string, Cookie> getCookies() => cookies;
    private readonly Map<string, Cookie> cookies = new();
}

public class Cookie
{
    private readonly string name;
    private readonly string value;
    public Cookie(string name, string value, string path, int maxAge, bool secure) { this.name = name; this.value = value; }
    public string getName() => name;
    public string getValue() => value;
}

public static class Page
{
    private static readonly Map<string, PageReference> Pages = new();
    public static void Register(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            Pages.put(name, new PageReference("/apex/" + name));
        }
    }

    public static PageReference get(string name) => Pages.containsKey(name) ? Pages.get(name) : new PageReference("/apex/" + name);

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
