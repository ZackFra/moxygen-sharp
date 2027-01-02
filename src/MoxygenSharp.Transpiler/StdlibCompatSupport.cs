using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace MoxygenSharp.Transpiler;

internal static class StdlibCompatSupport
{
    private static readonly Regex NestedClass = new(@"(?<![\w.])\w+(?:\.\w+)*<(?:[\w.\s,]|<(?<d>)|>(?<-d>))*(?(d)(?!))>\s*\.\s*class\b", RegexOptions.IgnoreCase);

    public static string Preprocess(string apex, string ns)
    {
        if (ns == "Moxygen" || apex == null || apex.IndexOf("class", StringComparison.OrdinalIgnoreCase) < 0 || !apex.Contains('<')) return apex;
        var masked = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (Match m in NestedClass.Matches(masked))
        {
            var type = m.Value.Substring(0, m.Value.LastIndexOf('>') + 1);
            if (type.Count(c => c == '<') > 2) edits.Add((m.Index, m.Length, "typeof(" + type + ")"));
        }

        return SourceScanner.Apply(apex, edits);
    }

    // Repairs `new Account { Name = "a")) }`, left behind when a constructor is the last argument of nested calls.
    public static string FixInitializers(string code, string ns)
    {
        if (ns == "Moxygen" || code == null || !code.Contains("new ")) return code;
        var m = SourceScanner.Mask(code, true);
        var sb = new StringBuilder(code);
        var changed = false;
        foreach (Match c in Regex.Matches(m, @"\bnew\s+\w+\s*\{\s*\w+\s*=(?!=)"))
        {
            var depth = 0;
            for (var i = m.IndexOf('{', c.Index) + 1; i < m.Length; i++)
            {
                if (m[i] is '(' or '[' or '{') depth++;
                else if (m[i] is ')' or ']' or '}')
                {
                    if (depth > 0) { depth--; continue; }
                    if (m[i] != ')') break;
                    var rest = Regex.Match(m.Substring(i, Math.Min(200, m.Length - i)), @"^[)\s]*\}");
                    if (!rest.Success) break;
                    sb[i] = '}';
                    sb[i + rest.Length - 1] = ')';
                    changed = true;
                    break;
                }
                else if (m[i] == ';' && depth == 0) break;
            }
        }

        return changed ? sb.ToString() : code;
    }

    public static string EmitCachePartitions(IEnumerable<string> roots)
    {
        var calls = new StringBuilder();
        var files = roots.Where(Directory.Exists).SelectMany(r => Directory.EnumerateFiles(r, "*", SearchOption.AllDirectories))
            .Where(f => f.EndsWith(".cachePartition-meta.xml", StringComparison.OrdinalIgnoreCase) || f.EndsWith(".cachePartition", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFullPath).Distinct().OrderBy(f => f, StringComparer.Ordinal);
        foreach (var file in files)
        {
            XElement root;
            try { root = MetadataXml.Load(file).Root; }
            catch (System.Xml.XmlException) { continue; }
            var name = Path.GetFileName(file).Split('.')[0];
            if (!Regex.IsMatch(name, @"^\w+$")) continue;
            var isDefault = root.Elements().Any(e => e.Name.LocalName == "isDefaultPartition" && e.Value.Trim() == "true");
            calls.AppendLine($"        Cache.RegisterPartition(\"local.{name}\", {(isDefault ? "true" : "false")});");
            calls.Append(Wide23DSupport.DisabledCache(root, name));
        }

        if (calls.Length == 0) return null;
        return "using System.Runtime.CompilerServices;\nusing Apex.System;\n\ninternal static class MoxygenCacheRegistration\n{\n" +
            "    [ModuleInitializer]\n    internal static void Register()\n    {\n" + calls + "    }\n}\n";
    }
}

internal static partial class LanguageCompatSupport
{
    private static readonly Regex NullChecked = new(@"\b(?:Assert\.isNull\s*\(|(?:ApexAssert\.areEqual|assertEquals|ApexStdlib\.Eq)\s*\(\s*null\s*,)\s*(?<recv>\w+)\s*\.\s*(?<field>@?\w+)\s*[,)]");

    // A primitive field of a deserialized class that the code expects to be null has to be nullable in C#.
    private static void WidenNullCheckedFields(Dictionary<string, string> codes, Symbols symbols)
    {
        var widen = new HashSet<(string Type, string Field)>();
        foreach (var code in codes.Values)
        {
            if (!code.Contains("deserialize")) continue;
            var m = SourceScanner.Mask(code, true);
            foreach (Match c in NullChecked.Matches(m))
            {
                var recv = c.Groups["recv"].Value;
                var decl = Regex.Matches(m.Substring(0, c.Index), @"(?<![\w.])(?<type>[\w.]+)\s+" + recv + @"\s*=").LastOrDefault();
                var type = decl == null ? null : symbols.Find(decl.Groups["type"].Value);
                if (type is not { User: true } || !Regex.IsMatch(m, @"typeof\(\s*(?:[\w.]+\.)?" + Regex.Escape(type.Name) + @"\s*\)")) continue;
                var field = c.Groups["field"].Value;
                var owner = symbols.Chain(type).FirstOrDefault(t => t.User && t.FieldTypes.ContainsKey(field.TrimStart('@')));
                if (owner != null && owner.FieldTypes[field.TrimStart('@')] is "int" or "long" or "decimal" or "double" or "bool") widen.Add((owner.Qualified, field));
            }
        }

        if (widen.Count == 0) return;
        foreach (var file in codes.Keys.ToList())
        {
            var code = codes[file];
            var m = SourceScanner.Mask(code, true);
            var edits = new List<(int, int, string)>();
            foreach (var type in Scan(m, false).Where(t => t.Kind == "class"))
            {
                foreach (var member in type.Members)
                {
                    if (member.IsMethod || member.Has("static") || !widen.Contains((type.Qualified, member.Name))) continue;
                    var at = Regex.Match(member.Header, @"\b" + member.Type + @"\b");
                    if (at.Success) edits.Add((member.Start + at.Index + at.Length, 0, "?"));
                }
            }

            if (edits.Count == 0) continue;
            codes[file] = Apply(code, edits);
            File.WriteAllText(file, codes[file]);
        }
    }

    private static readonly Regex OrderOp = new(@"(?<![<>=\-])(?:<=|>=|<(?![<=])|>(?![>=]))");
    private static readonly HashSet<string> StringMethods = new() { "toLowerCase", "toUpperCase", "trim", "substring", "left", "right", "ToString", "toString", "replace", "substringBefore", "substringAfter" };

    // Rewrites relational operators between strings, which C# does not define.
    private static string RewriteStringOrder(string code, Symbols symbols)
    {
        if (!code.Contains('<') && !code.Contains('>')) return code;
        var from = 0;
        var m = SourceScanner.Mask(code, true);
        var strings = Regex.Matches(m, @"\bstring\s+@?(\w+)").Select(d => d.Groups[1].Value).ToHashSet();
        while (true)
        {
            var op = OrderOp.Match(m, from);
            if (!op.Success) return code;
            from = op.Index + op.Length;
            var before = m[SourceScanner.PrevNonSpace(m, op.Index - 1) is var b && b >= 0 ? b : 0];
            var afterAt = SourceScanner.NextNonSpace(m, from);
            if (afterAt >= m.Length || !(SourceScanner.IsIdent(before) || before is '\u0001' or ')' or ']')) continue;
            var after = m[afterAt];
            if (!(SourceScanner.IsIdent(after) || after is '\u0001' or '(' or '@')) continue;
            if (char.IsDigit(after)) continue;
            if (before != '\u0001' && after != '\u0001' && before != ')' && after != '(' &&
                !strings.Contains(PrevWord(m, b)) && !strings.Contains(Regex.Match(m.Substring(afterAt, Math.Min(80, m.Length - afterAt)), @"^@?(\w+)").Groups[1].Value) &&
                !MayBeStringField(m, b, afterAt, symbols)) continue;
            if (op.Value[0] == '<' && op.Length == 1 && GenericSpan.End(m, op.Index) >= 0) continue;
            if (op.Value == ">" && GenericSpan.Start(m, op.Index) >= 0) continue;
            if (op.Length == 1 && Regex.IsMatch(m.Substring(Math.Max(0, op.Index - 200), Math.Min(400, m.Length - Math.Max(0, op.Index - 200))), @"\w<[\w.<>,\s?]+>\s*(?:@?\w+\s*[=;,){]|[){>])") && InTypeArgs(m, op.Index)) continue;
            var left = LeftOperand(m, op.Index);
            var right = RightOperand(m, op.Index + op.Length);
            if (left >= op.Index || right <= op.Index + op.Length) continue;
            var l = m.Substring(left, op.Index - left).Trim();
            var r = m.Substring(op.Index + op.Length, right - op.Index - op.Length).Trim();
            if (l.Length == 0 || r.Length == 0) continue;
            const string castCall = @"ApexCast\.To<(\w+)>\(";
            if (OrderOp.IsMatch(Regex.Replace(l, castCall, "(")) || OrderOp.IsMatch(Regex.Replace(r, castCall, "("))) continue;
            if (Regex.IsMatch(l, @"^-?\d") || (!IsStringOperand(l, m, op.Index, symbols) && !IsStringOperand(r, m, op.Index, symbols))) continue;
            var fn = op.Value switch { "<" => "Lt", "<=" => "Le", ">" => "Gt", _ => "Ge" };
            var call = $"{Rt}ApexStringOrder.{fn}({code.Substring(left, op.Index - left).Trim()}, {code.Substring(op.Index + op.Length, right - op.Index - op.Length).Trim()})";
            code = code.Substring(0, left) + call + code.Substring(right);
            from = left + call.Length;
            m = SourceScanner.Mask(code, true);
        }
    }

    private static bool MayBeStringField(string m, int before, int after, Symbols symbols)
    {
        var next = Regex.Match(m.Substring(after, Math.Min(120, m.Length - after)), @"^@?(\w+)(?:\s*\.\s*@?(\w+))?\s*(\()?");
        if (next.Groups[3].Success) return true;
        var prev = PrevWord(m, before);
        return symbols.Types.Values.Any(t => t.User && (t.FieldTypes.GetValueOrDefault(prev) == "string" ||
            t.FieldTypes.GetValueOrDefault(next.Groups[2].Success ? next.Groups[2].Value : next.Groups[1].Value) == "string"));
    }

    private static bool InTypeArgs(string m, int at)
    {
        var open = m[at] == '<' ? at : m.LastIndexOf('<', at);
        if (open <= 0 || !SourceScanner.IsIdent(m[open - 1])) return false;
        return Regex.IsMatch(m.Substring(open, Math.Min(200, m.Length - open)), @"^<[\w.<>,\s?]+>\s*(?:@?\w+\s*[=;,){]|[){>(])");
    }

    private static bool IsStringOperand(string e, string m, int at, Symbols symbols)
    {
        if (e.StartsWith('\u0001')) return Regex.IsMatch(e, "^\u0001+(?:\\s*\\+.*)?$");
        if (Regex.IsMatch(e, @"^(?:global::Apex\.System\.)?ApexCast\.To<string>\(") || Regex.IsMatch(e, @"^\(\s*string\s*\)") || Regex.IsMatch(e, @"^(?:String|string)\s*\.\s*(?:valueOf|join|format)\s*\(")) return true;
        var call = Regex.Match(e, @"^[\w.\u0001]+\.(\w+)\s*\([^()]*\)$");
        if (call.Success) return StringMethods.Contains(call.Groups[1].Value);
        var path = Regex.Match(e, @"^(?:(?<recv>@?\w+)\s*\.\s*)?(?<name>@?\w+)$");
        if (!path.Success) return false;
        var name = path.Groups["name"].Value.TrimStart('@');
        var recv = path.Groups["recv"].Value.TrimStart('@');
        var self = Scan(m, false).Where(t => t.Open < at && t.Close > at).OrderByDescending(t => t.Open).Select(t => symbols.Find(t.Qualified)).FirstOrDefault();
        string TypeOf(string id)
        {
            var found = Regex.Matches(m.Substring(0, at), @"(?<![\w.])(?<type>[A-Za-z_][\w.]*(?:<[^;(){}=]*>)?\??)\s+@?" + Regex.Escape(id) + @"\s*(?:=(?!=)|;|,|\)|\bin\b)")
                .Select(d => d.Groups["type"].Value).LastOrDefault(t => t is "string" or "int" or "long" or "decimal" or "double" or "object" or "bool" || !Keywords.Contains(t));
            return found ?? symbols.FieldType(self, id);
        }

        if (recv.Length == 0) return TypeOf(name) == "string";
        var owner = recv is "this" or "base" ? self : symbols.Find(TypeOf(recv) ?? recv);
        return owner is { User: true } && symbols.FieldType(owner, name) == "string";
    }
}
