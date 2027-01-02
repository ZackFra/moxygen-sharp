using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

public static partial class CustomObjectSupport
{
    // An Activity lookup is copied to both Task and Event, so its child relationship
    // name arrives twice. A parent exposes each child relationship name once.
    private static bool FirstChildRelationship(HashSet<string> seen, string name) => seen.Add(name);

    // Task keeps the shared Activity relationship name; Event yields it.
    internal static IEnumerable<CustomObject> ChildOrder(IEnumerable<CustomObject> children) =>
        children.OrderBy(c => string.Equals(c.Name, "Event", StringComparison.OrdinalIgnoreCase) ? 1 : 0);
}

internal static class MetadataXml
{
    // XDocument.Load(string) reads its argument as a URI and unescapes names such as
    // "Force%2Ecom - Free User.profile-meta.xml", which Salesforce writes for reserved characters.
    public static XDocument Load(string path)
    {
        if (!path.Contains('%')) return XDocument.Load(path);
        using var stream = File.OpenRead(path);
        return XDocument.Load(stream);
    }
}
