namespace Apex.System;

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
}
