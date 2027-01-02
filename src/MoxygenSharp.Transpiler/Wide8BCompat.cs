using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static class Wide8BCompat
{
    // A user declaration of an SObject method; comments and literals do not count.
    public static bool Declares(IEnumerable<string> files, string method)
    {
        var rx = new Regex(@"\s+" + method + @"\s*\(");
        return files.Any(f => f.Contains(method) && rx.IsMatch(SourceScanner.Mask(f, true)));
    }

    private static readonly Regex Template = new(@"\.md-meta\.xml\.(sample|example|template)$", RegexOptions.IgnoreCase);

    // Custom metadata rows, plus templates shipped in place of rows the project keeps out of source control.
    public static IEnumerable<(string File, string Name)> MetadataFiles(string root)
    {
        foreach (var file in Directory.GetFiles(root, "*.md-meta.xml", SearchOption.AllDirectories)) yield return (file, Path.GetFileName(file));
        foreach (var file in Directory.EnumerateFiles(root, "*.md-meta.xml.*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
        {
            var m = Template.Match(file);
            if (!m.Success) continue;
            var real = file.Substring(0, m.Index) + ".md-meta.xml";
            if (File.Exists(real)) continue;
            try { if (MetadataXml.Load(file).Root?.Name.LocalName != "CustomMetadata") continue; }
            catch (System.Xml.XmlException) { continue; }
            yield return (file, Path.GetFileName(real));
        }
    }

    private static readonly Regex AddressPart = new(@"(?<![\w])(?:(?<o>[A-Za-z]\w*)\s*\.\s*)?(?<f>[A-Za-z][A-Za-z0-9]*(?:_[A-Za-z0-9]+)*)__(?:CountryCode|StateCode)__s\b", RegexOptions.IgnoreCase);
    private static readonly Regex Quoted = new(@"'([A-Za-z]\w*)'");

    // Projects that ship no field metadata may still name the parts of a custom address field.
    public static void InferAddressFields(IEnumerable<string> roots, IEnumerable<string> sources, Action<string, string> add)
    {
        var texts = sources?.Where(s => s != null && s.Contains("code__s", StringComparison.OrdinalIgnoreCase)).ToList();
        if (texts == null || texts.Count == 0) return;
        if (roots.Where(Directory.Exists).Any(r => Directory.EnumerateFiles(r, "*__c.field-meta.xml", SearchOption.AllDirectories).Any())) return;
        foreach (var text in texts)
        {
            var mask = SourceScanner.Mask(text, false);
            var head = mask.IndexOf("class", StringComparison.OrdinalIgnoreCase);
            if (head < 0 || Regex.IsMatch(mask.Substring(0, head), @"@\s*istest\b", RegexOptions.IgnoreCase)) continue;
            var code = Regex.Replace(text, @"/\*.*?\*/|//[^\n]*", " ", RegexOptions.Singleline);
            foreach (Match m in AddressPart.Matches(code))
            {
                var owner = Standard(m.Groups["o"].Value);
                if (owner == null)
                {
                    // The object is usually named in a literal just before the field.
                    var before = code.Substring(Math.Max(0, m.Index - 200), Math.Min(200, m.Index));
                    owner = Quoted.Matches(before).Select(q => Standard(q.Groups[1].Value)).LastOrDefault(o => o != null);
                }
                if (owner != null) add(owner, m.Groups["f"].Value + "__c");
            }
        }
    }

    private static string Standard(string name) => name is { Length: > 0 } && char.IsUpper(name[0]) && !name.Contains("__") ? StandardSchema.Canonical(name) : null;
}
