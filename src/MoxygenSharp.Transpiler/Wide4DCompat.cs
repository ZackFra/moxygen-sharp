using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide4DCompat
{
    // Name for the hidden foreach variable that does not collide with a user local.
    public static string LoopItem(string code, string name)
    {
        var item = name + "Item";
        var at = code.IndexOf(item, StringComparison.Ordinal);
        while (at >= 0)
        {
            var end = at + item.Length;
            if ((at == 0 || !SourceScanner.IsIdent(code[at - 1])) && (end >= code.Length || !SourceScanner.IsIdent(code[end]))) return name + "__mxItem";
            at = code.IndexOf(item, end, StringComparison.Ordinal);
        }
        return item;
    }

    private static readonly Regex DescribeProperty = new(@"\G\s*\.\s*(?<p>name|label|labelPlural|keyPrefix|localName|accessible|createable|updateable|deletable|queryable|searchable|custom|customSetting|mergeable|undeletable)\b(?!\s*\()", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // SObjectType.Account.name reads a describe property.
    public static (int Length, string Text)? DescribeMember(string masked, int at)
    {
        var m = DescribeProperty.Match(masked, at);
        if (!m.Success) return null;
        var p = m.Groups["p"].Value.ToLowerInvariant();
        var method = p switch
        {
            "name" => "getName", "label" => "getLabel", "labelplural" => "getLabelPlural", "keyprefix" => "getKeyPrefix", "localname" => "getLocalName",
            "customsetting" => "isCustomSetting",
            _ => "is" + char.ToUpperInvariant(p[0]) + p.Substring(1)
        };
        return (m.Length, ".getDescribe()." + method + "()");
    }
}

internal static class FolderResources
{
    // Unzipped static resource folders are deployed as zip archives.
    public static IEnumerable<(string Name, string Meta, byte[] Body)> In(IEnumerable<string> folders, long max)
    {
        foreach (var dir in folders.SelectMany(Directory.GetDirectories).OrderBy(d => d, StringComparer.Ordinal))
        {
            var meta = dir + ".resource-meta.xml";
            if (!File.Exists(meta)) continue;
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal).ToArray();
            if (files.Sum(f => new FileInfo(f).Length) > max) continue;
            using var stream = new MemoryStream();
            using (var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Create, true))
                foreach (var f in files)
                {
                    var entry = zip.CreateEntry(Path.GetRelativePath(dir, f).Replace('\\', '/'));
                    entry.LastWriteTime = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
                    using var w = entry.Open();
                    w.Write(File.ReadAllBytes(f));
                }
            yield return (Path.GetFileName(dir), File.ReadAllText(meta), stream.ToArray());
        }
    }
}
