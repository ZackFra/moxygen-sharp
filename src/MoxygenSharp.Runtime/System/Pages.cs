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
}
