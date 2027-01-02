using System.Text.RegularExpressions;

namespace MoxygenSharp.Transpiler;

internal static partial class LanguageCompatSupport
{
    private static readonly Regex ShadowEnum = new(@"(?<![\w.@])enum\s+(SObjectType)\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    // Instance initializer blocks run as methods, which cannot assign readonly fields.
    private static void LoosenBlockFinals(TypeDecl type, List<Member> blocks, string m, List<(int, int, string)> edits)
    {
        if (blocks.Count == 0) return;
        var body = string.Join("\n", blocks.Select(b => m.Substring(b.Body, b.BodyEnd - b.Body)));
        foreach (var f in type.Members)
        {
            if (f.IsMethod || f.Body >= 0 || f.Name == null || !f.Has("final") || f.Has("static")) continue;
            if (!Regex.IsMatch(body, @"(?:(?<![\w.])|(?<=\bthis\s*\.\s*))" + Regex.Escape(f.Name) + @"\s*=(?![=>])", RegexOptions.IgnoreCase)) continue;
            var mod = Regex.Match(f.Header, @"\bfinal\b", RegexOptions.IgnoreCase);
            if (mod.Success) edits.Add((f.Start + mod.Index, mod.Length, ""));
        }
    }

    // An inner enum named SObjectType hides the built-in type inside its class.
    private static string QualifyShadowEnums(string apex)
    {
        if (!ShadowEnum.IsMatch(apex)) return apex;
        var m = SourceScanner.Mask(apex, false);
        var edits = new List<(int, int, string)>();
        foreach (var e in Scan(m, true).Where(t => t.Kind == "enum" && t.Outer != null && ShadowEnum.IsMatch(t.Header)))
        {
            var outer = e.Outer;
            var text = m.Substring(outer.Open, outer.Close - outer.Open);
            foreach (Match x in Regex.Matches(text, @"(?<![\w.@])" + e.Name + @"\b(?=\s*\.\s*[A-Za-z_])", RegexOptions.IgnoreCase))
            {
                var at = outer.Open + x.Index;
                if (at > e.Open && at < e.Close) continue;
                edits.Add((at, 0, outer.Name + "."));
            }
        }
        return Apply(apex, edits);
    }
}

internal static partial class NameResolutionSupport
{
    private sealed partial class Resolver
    {
        // `[SELECT Body FROM ApexClass].body` reads a field of the queried object.
        private void RecaseQueryField(int from, int close)
        {
            if (!Is(from, "select") || !Dot(close + 1) || !Id(close + 2) || T(close + 3) == "(") return;
            for (var k = from + 1; k < close; k++)
            {
                if (T(k) == "(" && t[k].Match > k) { k = t[k].Match; continue; }
                if (!Is(k, "from")) continue;
                if (!Id(k + 1) || Dot(k + 2)) return;
                var type = w.Lookup(T(k + 1), self);
                if (type == null || !type.IsSObject) return;
                var use = T(close + 2);
                if (Eq(use, "id") || Eq(use, "sobjecttype")) return;
                var sym = w.Member(type, use, false);
                if (sym != null && !sym.Static) Put(close + 2, InstanceName(type, sym, use));
                return;
            }
        }
    }
}
