using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

// Platform events, REST annotations, static resources and org limits.
internal static class PlatformCompatSupport
{
    private const long MaxEmbeddedResource = 5 * 1024 * 1024;
    private static readonly Regex Qualifier = new(@"(?<![\w\.])(?:Apex\.System\.)?System\.(OrgLimits?|EventBus|RestRequest|RestResponse|RestContext|HttpRequest|HttpResponse|Http|StaticResourceCalloutMock|MultiStaticResourceCalloutMock|HttpCalloutMock|RoundingMode)\b");
    private static readonly Regex Annotation = new(@"\[(?<name>restresource|httpget|httppost|httpput|httppatch|httpdelete)\b(?<args>\([^\]]*\))?\]", RegexOptions.IgnoreCase);
    private static readonly Regex Constructor = new(@"\bnew\s+(\w+)\s*\(\s*\w+\s*=(?!=)", RegexOptions.IgnoreCase);
    private static readonly Regex Setup = new(@"\[SetUp\](?:\s*\[[^\]]*\])*\s*[^{;]*?\(\s*\)\s*\{");
    private static readonly Regex LimitCase = new(@"(?<![\w\.])Limits\.(?<name>get(?:Limit)?(?:PublishImmediateDML|DmlStatements|DmlRows))\b", RegexOptions.IgnoreCase);
    private static readonly string[] Annotations = { "RestResource", "HttpGet", "HttpPost", "HttpPut", "HttpPatch", "HttpDelete" };
    private static readonly string[] LimitNames = { "getPublishImmediateDML", "getLimitPublishImmediateDML", "getDmlStatements", "getLimitDmlStatements", "getDmlRows", "getLimitDmlRows" };

    // Runs last: earlier passes restore the source casing of identifiers.
    public static void Apply(string dir, string ns)
    {
        if (ns == "Moxygen") return;
        foreach (var file in Directory.GetFiles(dir, "*.cs"))
        {
            var code = File.ReadAllText(file);
            var updated = Postprocess(code, ns);
            if (updated != code) File.WriteAllText(file, updated);
        }
    }

    public static string Postprocess(string code, string ns)
    {
        if (ns == "Moxygen" || code == null) return code;
        var masked = SourceScanner.Mask(code, true);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Qualifier.Matches(masked)) edits.Add((m.Index, m.Length, "global::Apex.System." + m.Groups[1].Value));
        foreach (Match m in LimitCase.Matches(masked))
        {
            var g = m.Groups["name"];
            edits.Add((g.Index, g.Length, LimitNames.First(n => n.Equals(g.Value, StringComparison.OrdinalIgnoreCase))));
        }

        foreach (Match m in Annotation.Matches(masked))
        {
            var name = Annotations.First(n => n.Equals(m.Groups["name"].Value, StringComparison.OrdinalIgnoreCase));
            var args = m.Groups["args"];
            var text = args.Success ? Regex.Replace(code.Substring(args.Index, args.Length), @"urlmapping\s*=", "urlMapping=", RegexOptions.IgnoreCase) : "";
            edits.Add((m.Index, m.Length, "[" + name + text + "]"));
        }

        foreach (Match m in Setup.Matches(masked))
        {
            var open = m.Index + m.Length - 1;
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            edits.Add((open + 1, 0, " try {"));
            edits.Add((close, 0, "} finally { global::Apex.System.Limits.EndTestSetup(); } "));
        }

        return SourceScanner.Apply(code, edits);
    }

    // The generator's initializer regex can run past the constructor's closing
    // parenthesis, e.g. `f(new T(A = 'x'))`. Those constructors are converted here.
    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || apex == null || !Constructor.IsMatch(apex)) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match m in Constructor.Matches(masked))
        {
            var open = masked.IndexOf('(', m.Index);
            var close = SourceScanner.FindClose(masked, open);
            if (close < 0) continue;
            var end = masked.IndexOf(';', close);
            if (end < 0) end = masked.Length;
            var probe = apex.Substring(m.Index, close - m.Index) + "\u0002" + apex.Substring(close + 1, end - close - 1);
            var exact = apex.Substring(m.Index, close - m.Index + 1);
            var converted = ApexSharp.ApexParser.Toolbox.GenericExpressionHelper.ConvertApexConstructorInitializerToCSharp(exact);
            if (converted == exact) continue;
            // With the real closer hidden, any match by the generator overshoots.
            var overshoot = ApexSharp.ApexParser.Toolbox.GenericExpressionHelper.ConvertApexConstructorInitializerToCSharp(probe);
            if (!overshoot.StartsWith("new " + m.Groups[1].Value + " {", StringComparison.Ordinal)) continue;
            edits.Add((open, 1, " { "));
            edits.Add((close, 1, " }"));
        }

        return SourceScanner.Apply(apex, edits);
    }

    public static string Emit(IEnumerable<string> roots, IEnumerable<string> sources)
    {
        var dirs = roots.Where(Directory.Exists).ToList();
        var calls = new StringBuilder();
        foreach (var meta in dirs.SelectMany(d => Directory.GetFiles(d, "*__e.object-meta.xml", SearchOption.AllDirectories)).Distinct())
        {
            var root = MetadataXml.Load(meta).Root;
            var behavior = root?.Element(root.Name.Namespace + "publishBehavior")?.Value?.Trim();
            if (string.IsNullOrEmpty(behavior)) continue;
            var name = Path.GetFileName(meta);
            name = name.Substring(0, name.Length - ".object-meta.xml".Length);
            calls.AppendLine($"        EventBusRuntime.RegisterBehavior({DescribeMetadataSupport.Literal(name)}, {DescribeMetadataSupport.Literal(behavior)});");
        }

        if (sources.Any(s => s.Contains("StaticResourceCalloutMock", StringComparison.OrdinalIgnoreCase)))
        {
            var folders = dirs.SelectMany(d => Directory.GetDirectories(d, "staticresources", SearchOption.AllDirectories)).Distinct();
            foreach (var file in folders.SelectMany(Directory.GetFiles).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (file.EndsWith("-meta.xml", StringComparison.OrdinalIgnoreCase) || new FileInfo(file).Length > MaxEmbeddedResource) continue;
                var body = Convert.ToBase64String(File.ReadAllBytes(file));
                calls.AppendLine($"        StaticResourceCatalog.Register({DescribeMetadataSupport.Literal(Path.GetFileNameWithoutExtension(file))}, \"{body}\");");
            }
        }

        foreach (var (suffix, method) in new[] { (".permissionsetgroup-meta.xml", "RegisterGroup"), (".mutingpermissionset-meta.xml", "RegisterMuting"), (".app-meta.xml", "RegisterApp"), (".queue-meta.xml", "RegisterQueue"), (".group-meta.xml", "RegisterPublicGroup"), (".notiftype-meta.xml", "RegisterNotificationType") })
        {
            foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*" + suffix, SearchOption.AllDirectories)).Distinct().OrderBy(f => f, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                name = name.Substring(0, name.Length - suffix.Length);
                calls.AppendLine($"        RecipesCompat.{method}({DescribeMetadataSupport.Literal(name)}, {DescribeMetadataSupport.Literal(File.ReadAllText(file))});");
            }
        }

        foreach (var (suffix, kind, gate) in new[] { (".listView-meta.xml", "ListView", @"\bListView\b"), (".report-meta.xml", "Report", @"\bReport\b"), (".namedCredential-meta.xml", "NamedCredential", @"\bNamedCredential\b"), (".reportFolder-meta.xml", "Folder", @"\b(Folder|Report)\b"), (".quickAction-meta.xml", "QuickAction", @"\bQuickAction\s*\."), (".layout-meta.xml", "Layout", @"\bMetadata\s*\.\s*Operations\b") })
        {
            if (!sources.Any(s => Regex.IsMatch(s, gate, RegexOptions.IgnoreCase))) continue;
            foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*" + suffix, SearchOption.AllDirectories)).Distinct().OrderBy(f => f, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                name = name.Substring(0, name.Length - suffix.Length);
                var folder = Path.GetDirectoryName(file);
                var owner = kind == "ListView" ? Path.GetFileName(Path.GetDirectoryName(folder)) : kind == "Report" ? Path.GetFileName(folder) : "";
                calls.AppendLine($"        SetupMetadata.Register(\"{kind}\", {DescribeMetadataSupport.Literal(owner)}, {DescribeMetadataSupport.Literal(name)}, {DescribeMetadataSupport.Literal(File.ReadAllText(file))});");
            }
        }

        if (sources.Any(s => s.Contains("ApiVersion", StringComparison.OrdinalIgnoreCase)))
        {
            var versions = new StringBuilder();
            foreach (var file in dirs.SelectMany(d => Directory.GetFiles(d, "*.cls-meta.xml", SearchOption.AllDirectories)).Distinct().OrderBy(f => f, StringComparer.Ordinal))
            {
                var m = Regex.Match(File.ReadAllText(file), @"<apiVersion>\s*([\d.]+)\s*</apiVersion>");
                var name = Path.GetFileName(file);
                if (m.Success) versions.Append(name.Substring(0, name.Length - ".cls-meta.xml".Length)).Append('=').Append(m.Groups[1].Value).Append(';');
            }
            if (versions.Length > 0) calls.AppendLine($"        RecipesCompat.RegisterApiVersions({DescribeMetadataSupport.Literal(versions.ToString())});");
        }

        if (sources.Any(s => Regex.IsMatch(s, @"\bFROM\s+StaticResource\b", RegexOptions.IgnoreCase)))
        {
            var folders = dirs.SelectMany(d => Directory.GetDirectories(d, "staticresources", SearchOption.AllDirectories)).Distinct().ToArray();
            foreach (var (folderName, folderMeta, body) in FolderResources.In(folders, MaxEmbeddedResource))
            {
                var literal = DescribeMetadataSupport.Literal(folderName);
                string MetaTag(string tag) => DescribeMetadataSupport.Literal(Regex.Match(folderMeta, $"<{tag}>\\s*([^<]*?)\\s*</{tag}>").Groups[1].Value);
                calls.AppendLine($"        RecipesCompat.RegisterResource({literal}, \"{Convert.ToBase64String(body)}\");");
                calls.AppendLine($"        RecipesCompat.RegisterResourceMeta({literal}, {MetaTag("contentType")}, {MetaTag("cacheControl")});");
            }
            foreach (var file in folders.SelectMany(Directory.GetFiles).OrderBy(f => f, StringComparer.Ordinal))
            {
                if (file.EndsWith("-meta.xml", StringComparison.OrdinalIgnoreCase) || new FileInfo(file).Length > MaxEmbeddedResource) continue;
                var resource = DescribeMetadataSupport.Literal(Path.GetFileNameWithoutExtension(file));
                calls.AppendLine($"        RecipesCompat.RegisterResource({resource}, \"{Convert.ToBase64String(File.ReadAllBytes(file))}\");");
                var metaFile = Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + ".resource-meta.xml");
                if (File.Exists(metaFile))
                {
                    var meta = File.ReadAllText(metaFile);
                    string Tag(string tag) => DescribeMetadataSupport.Literal(Regex.Match(meta, $"<{tag}>\\s*([^<]*?)\\s*</{tag}>").Groups[1].Value);
                    calls.AppendLine($"        RecipesCompat.RegisterResourceMeta({resource}, {Tag("contentType")}, {Tag("cacheControl")});");
                }
            }
        }

        Wide4ECompat.EmitStandardValueSets(dirs, calls);
        StateCountryPicklists.Emit(dirs, calls);
        SharingRulesSupport.Emit(dirs, calls);
        Wide18CCompat.Emit(dirs, sources, calls);
        if (calls.Length == 0) return null;
        return "using Apex.System;\n\nnamespace Apex.SObjects;\n\ninternal static class MoxygenPlatformRegistration\n{\n" +
            "    [global::System.Runtime.CompilerServices.ModuleInitializer]\n    internal static void Register()\n    {\n" + calls + "    }\n}\n";
    }
}
