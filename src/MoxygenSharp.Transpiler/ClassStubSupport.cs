using System.Text;
using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

/// <summary>
/// Adds a dispatch guard to stubbable instance methods so Test.createStub can
/// intercept calls on concrete Apex classes. The guard adds no members or types.
/// </summary>
public static class ClassStubSupport
{
    private const string Runtime = "global::Apex.System.ClassStubs";

    private static readonly HashSet<string> CSharpModifiers = new(StringComparer.Ordinal)
    {
        "public", "private", "protected", "internal", "static", "virtual", "override", "abstract", "new", "sealed", "async", "readonly"
    };

    private sealed class Method
    {
        public string Header;
        public string Name;
        public string Parameters;
        public int BodyStart = -1;
    }

    private sealed class TypeDecl
    {
        public string Kind;
        public string Name;
        public int Start;
        public bool Nested;
        public List<Method> Methods = new();
    }

    public static void Instrument(IEnumerable<TranspileResult> results)
    {
        foreach (var result in results)
        {
            if (!result.Success || !result.SourcePath.EndsWith(".cls", StringComparison.OrdinalIgnoreCase)) continue;
            var apex = File.ReadAllText(result.SourcePath);
            var csharp = File.ReadAllText(result.OutputPath);
            var updated = Rewrite(apex, csharp);
            if (!ReferenceEquals(updated, csharp)) File.WriteAllText(result.OutputPath, updated);
        }
    }

    public static string Rewrite(string apex, string csharp)
    {
        if (csharp.Contains("[global::Apex.System.MoxygenStubbableAttribute(")) return csharp;

        // The documented provider form qualifies the interface with System.
        csharp = Regex.Replace(csharp, @"(?<=[:,]\s*)(?:Apex\.)?System\.StubProvider\b", "global::Apex.System.StubProvider");
        var source = Scan(Mask(apex, apex: true), apex: true).FirstOrDefault(t => !t.Nested);
        var target = Scan(Mask(csharp, apex: false), apex: false).FirstOrDefault(t => !t.Nested);
        if (source == null || target == null || source.Kind != "class" || target.Kind != "class") return csharp;

        var constructors = source.Methods.Where(m => m.Name.Equals(source.Name, StringComparison.OrdinalIgnoreCase)).ToList();
        var onlyPrivateConstructors = constructors.Count > 0 && constructors.All(m => !IsVisible(m.Header));

        var declared = source.Methods
            .Where(m => !m.Name.Equals(source.Name, StringComparison.OrdinalIgnoreCase) && !HasWord(m.Header, "static"))
            .ToLookup(m => Key(m.Name, SplitParameters(m.Parameters).Count));
        var seen = new Dictionary<string, int>();

        var edits = new List<(int At, string Text)>
        {
            (target.Start, $"[global::Apex.System.MoxygenStubbableAttribute({(onlyPrivateConstructors ? "true" : "false")})] ")
        };

        foreach (var method in target.Methods)
        {
            if (method.BodyStart < 0 || method.Name.Equals(target.Name, StringComparison.OrdinalIgnoreCase)) continue;
            var header = Regex.Replace(method.Header, @"\[[^\]]*\]", " ").Trim();
            if (header.Contains('=') || method.Header.Contains("[ApexSharpGenerated]") || method.Header.Contains("[Test]")) continue;

            var tokens = Regex.Split(header, @"\s+").Where(t => t.Length > 0).ToList();
            var modifiers = tokens.TakeWhile(CSharpModifiers.Contains).ToList();
            if (modifiers.Contains("static") || modifiers.Contains("abstract") || modifiers.Contains("async")) continue;
            var returnType = string.Join(" ", tokens.Skip(modifiers.Count));
            if (!IsType(returnType)) continue;

            var parameters = SplitParameters(method.Parameters);
            var name = method.Name.TrimStart('@');
            var key = Key(name, parameters.Count);
            if (!declared.Contains(key) && name.EndsWith("_m", StringComparison.Ordinal)) key = Key(name[..^2], parameters.Count);
            var candidates = declared[key].ToList();
            seen.TryGetValue(key, out var index);
            seen[key] = index + 1;

            string apexName;
            if (index < candidates.Count)
            {
                if (!IsVisible(candidates[index].Header)) continue;
                apexName = candidates[index].Name;
            }
            else
            {
                if (!modifiers.Contains("public") && !modifiers.Contains("protected")) continue;
                apexName = name;
            }

            var guard = Guard(apexName, returnType, parameters);
            if (guard != null) edits.Add((method.BodyStart, guard));
        }

        var output = new StringBuilder(csharp.Length + edits.Count * 200);
        var position = 0;
        foreach (var (at, text) in edits.OrderBy(e => e.At))
        {
            output.Append(csharp, position, at - position).Append(text);
            position = at;
        }

        return output.Append(csharp, position, csharp.Length - position).ToString();
    }

    private static string Guard(string name, string returnType, List<string> parameters)
    {
        var types = new List<string>();
        var names = new List<string>();
        var values = new List<string>();
        foreach (var parameter in parameters)
        {
            var match = Regex.Match(Regex.Replace(parameter, @"^\s*(\[[^\]]*\]\s*)+", ""), @"^(.+?)\s+(@?\w+)$", RegexOptions.Singleline);
            if (!match.Success || !IsType(match.Groups[1].Value.Trim())) return null;
            var value = match.Groups[2].Value;
            types.Add($"typeof({match.Groups[1].Value.Trim()})");
            names.Add($"\"{value.TrimStart('@')}\"");
            values.Add(value);
        }

        var args = parameters.Count == 0
            ? "null, null, null"
            : $"new global::System.Type[] {{ {string.Join(", ", types)} }}, new string[] {{ {string.Join(", ", names)} }}, new object[] {{ {string.Join(", ", values)} }}";
        var call = returnType == "void"
            ? $"{Runtime}.InvokeVoid(this, \"{name}\", {args}); return;"
            : $"return {Runtime}.Invoke<{returnType}>(this, \"{name}\", {args});";
        return $" if ({Runtime}.Any && {Runtime}.IsStub(this)) {{ {call} }} ";
    }

    private static bool IsType(string type) => Regex.IsMatch(type, @"^[A-Za-z_@][\w.@]*(<[\w.@<>,\s?\[\]]+>)?(\[\])*\??$");

    private static string Key(string name, int arity) => name.ToLowerInvariant() + "/" + arity;

    private static bool HasWord(string header, string word) =>
        Regex.IsMatch(StripAnnotations(header), $@"(?<![\w.]){word}(?![\w.])", RegexOptions.IgnoreCase);

    private static bool IsVisible(string header) => HasWord(header, "(public|global|protected|webservice)");

    private static string StripAnnotations(string header) => Regex.Replace(header, @"@\w+(\s*\([^)]*\))?", " ");

    private static List<string> SplitParameters(string parameters)
    {
        var parts = new List<string>();
        if (string.IsNullOrWhiteSpace(parameters)) return parts;
        var depth = 0;
        var start = 0;
        for (var i = 0; i < parameters.Length; i++)
        {
            if (parameters[i] is '<' or '(' or '[') depth++;
            else if (parameters[i] is '>' or ')' or ']') depth--;
            else if (parameters[i] == ',' && depth == 0)
            {
                parts.Add(parameters[start..i].Trim());
                start = i + 1;
            }
        }

        parts.Add(parameters[start..].Trim());
        return parts;
    }

    private static readonly Regex TypeHeader = new(@"(?<![\w.@])(class|interface|enum)\s+(@?\w+)", RegexOptions.IgnoreCase);
    private static readonly Regex MethodHeader = new(@"^(?<header>[^=]*?)(?<![\w.])(?<name>@?\w+)\s*\(", RegexOptions.Singleline);

    private static List<TypeDecl> Scan(string code, bool apex)
    {
        var found = new List<TypeDecl>();
        ScanScope(code, 0, code.Length, null, apex, found);
        return found;
    }

    private static void ScanScope(string code, int start, int end, TypeDecl owner, bool apex, List<TypeDecl> found)
    {
        var segment = start;
        var i = start;
        while (i < end)
        {
            var c = code[i];
            if (c == ';')
            {
                if (owner?.Kind == "class") AddMethod(code, segment, i, -1, owner, apex);
                segment = ++i;
                continue;
            }

            if (c != '{')
            {
                i++;
                continue;
            }

            var close = Match(code, i, end, '{', '}');
            var text = code[segment..i];
            var type = TypeHeader.Match(text);
            if (type.Success && !text[..type.Index].Contains('=') && !text[type.Index..].Contains('('))
            {
                var offset = 0;
                while (offset < text.Length && char.IsWhiteSpace(text[offset])) offset++;
                var decl = new TypeDecl
                {
                    Kind = type.Groups[1].Value.ToLowerInvariant(),
                    Name = type.Groups[2].Value.TrimStart('@'),
                    Start = segment + offset,
                    Nested = owner != null
                };
                found.Add(decl);
                if (decl.Kind == "class") ScanScope(code, i + 1, close, decl, apex, found);
            }
            else if (owner == null)
            {
                ScanScope(code, i + 1, close, null, apex, found);
            }
            else if (text.Contains('=') && !Regex.IsMatch(text, @"\)\s*:\s*(base|this)\s*\("))
            {
                // Initializer braces belong to the current declaration.
                i = close + 1;
                continue;
            }
            else
            {
                AddMethod(code, segment, i, i + 1, owner, apex);
            }

            segment = i = close + 1;
        }
    }

    private static void AddMethod(string code, int start, int end, int body, TypeDecl owner, bool apex)
    {
        var text = code[start..end];
        if (text.Contains('=')) return;
        var searchable = apex
            ? Regex.Replace(text, @"@\w+(\s*\([^)]*\))?", m => new string(' ', m.Length))
            : Regex.Replace(text, @"^\s*(\[[^\]]*\]\s*)+", m => new string(' ', m.Length));
        var match = MethodHeader.Match(searchable);
        if (!match.Success) return;
        var open = match.Index + match.Length - 1;
        var close = Match(searchable, open, searchable.Length, '(', ')');
        if (close >= searchable.Length) return;
        var header = match.Groups["header"].Value;
        var name = match.Groups["name"].Value;
        if (string.IsNullOrWhiteSpace(header) && !name.Equals(owner.Name, StringComparison.OrdinalIgnoreCase)) return;
        owner.Methods.Add(new Method
        {
            Header = apex ? header : text[..match.Groups["name"].Index],
            Name = name,
            Parameters = text[(open + 1)..close],
            BodyStart = body
        });
    }

    private static int Match(string code, int open, int end, char left, char right)
    {
        var depth = 0;
        for (var i = open; i < end; i++)
        {
            if (code[i] == left) depth++;
            else if (code[i] == right && --depth == 0) return i;
        }

        return end;
    }

    // Blanks comments and literals while keeping offsets.
    private static string Mask(string code, bool apex)
    {
        var chars = code.ToCharArray();
        var i = 0;
        void Blank(int from, int to)
        {
            for (var k = from; k < to && k < chars.Length; k++)
                if (chars[k] != '\n') chars[k] = ' ';
        }

        while (i < code.Length)
        {
            var c = code[i];
            var next = i + 1 < code.Length ? code[i + 1] : '\0';
            if (c == '/' && next == '/')
            {
                var stop = code.IndexOf('\n', i);
                if (stop < 0) stop = code.Length;
                Blank(i, stop);
                i = stop;
            }
            else if (c == '/' && next == '*')
            {
                var stop = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
                stop = stop < 0 ? code.Length : stop + 2;
                Blank(i, stop);
                i = stop;
            }
            else if (c == '\'' || (!apex && c == '"'))
            {
                var verbatim = !apex && c == '"' && i > 0 && code[i - 1] == '@';
                var j = i + 1;
                while (j < code.Length)
                {
                    if (!verbatim && code[j] == '\\') { j += 2; continue; }
                    if (code[j] == c)
                    {
                        if (verbatim && j + 1 < code.Length && code[j + 1] == '"') { j += 2; continue; }
                        break;
                    }
                    j++;
                }
                Blank(i + 1, j);
                i = j + 1;
            }
            else
            {
                i++;
            }
        }

        return new string(chars);
    }
}
