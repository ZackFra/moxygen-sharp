using System.Text;

namespace MoxygenSharp.Transpiler;

// Address settings metadata turns on state and country picklists.
internal static class StateCountryPicklists
{
    public static void Emit(IEnumerable<string> dirs, StringBuilder calls)
    {
        var file = dirs.SelectMany(d => new[] { "Address.settings-meta.xml", "Address.settings" }
                .SelectMany(n => Directory.GetFiles(d, n, SearchOption.AllDirectories)))
            .Distinct().OrderBy(f => f, StringComparer.Ordinal).FirstOrDefault();
        if (file == null) return;
        try { MetadataXml.Load(file); } catch (System.Xml.XmlException) { return; }
        calls.AppendLine($"        StateCountryPicklists.Register({DescribeMetadataSupport.Literal(File.ReadAllText(file))});");
    }
}
