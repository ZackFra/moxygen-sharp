using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Apex.System;

// Rewrites Java regular expressions so the .NET engine reads them the way Java does.
internal sealed class Wide15MRegex
{
    private const string W = "a-zA-Z_0-9";
    private const string NotW = @"\u0000-/:-@\[-\^`{-\uFFFF";
    private const string D = "0-9";
    private const string NotD = @"\u0000-/:-\uFFFF";
    private const string S = @" \t\n\x0B\f\r";
    private const string NotS = @"\u0000-\u0008\u000E-\u001F!-\uFFFF";
    private const string H = @" \t\u00A0\u1680\u180E\u2000-\u200A\u202F\u205F\u3000";
    private const string NotH = @"\u0000-\u0008\u000A-\u001F!-\u009F\u00A1-\u167F\u1681-\u180D\u180F-\u1FFF\u200B-\u202E\u2030-\u205E\u2060-\u2FFF\u3001-\uFFFF";
    private const string V = @"\n\x0B\f\r\u0085\u2028\u2029";
    private const string NotV = @"\u0000-\u0009\u000E-\u0084\u0086-\u2027\u202A-\uFFFF";
    private const string Word = "[a-zA-Z_0-9]";

    private static readonly Regex FlagGroup = new(@"\G\(\?([idmsuxU]*)(?:-([idmsuxU]+))?([:)])", RegexOptions.Compiled);
    private static readonly Regex AnyFlag = new(@"\(\?[dmsx]*i", RegexOptions.Compiled);
    private static readonly Regex HardFold = new(@"\\[1-9k]|\(\?[idmsx-]*[uUx]", RegexOptions.Compiled);

    private static readonly Dictionary<string, string> Props = new(StringComparer.OrdinalIgnoreCase)
    {
        ["latin"] = @"A-Za-z\u00AA\u00BA\u00C0-\u00D6\u00D8-\u00F6\u00F8-\u02B8\u02E0-\u02E4\u1D00-\u1D25\u1D2C-\u1D5C\u1D62-\u1D65\u1D6B-\u1D77\u1D79-\u1DBE\u1E00-\u1EFF\u2071\u207F\u2090-\u209C\u2C60-\u2C7F\uA722-\uA787\uA78B-\uA7FF\uAB30-\uAB5A\uAB5C-\uAB64\uFB00-\uFB06\uFF21-\uFF3A\uFF41-\uFF5A",
        ["greek"] = @"\u0370-\u0373\u0375-\u0377\u037A-\u037D\u037F\u0384\u0386\u0388-\u03E1\u03F0-\u03FF\u1F00-\u1FFE",
        ["cyrillic"] = @"\u0400-\u0484\u0487-\u052F\u1C80-\u1C88\u2DE0-\u2DFF\uA640-\uA69F",
        ["han"] = @"\u2E80-\u2FD5\u3005\u3007\u3021-\u3029\u3038-\u303B\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF",
        ["hiragana"] = @"\u3041-\u3096\u309D-\u309F",
        ["katakana"] = @"\u30A1-\u30FA\u30FD-\u30FF\u31F0-\u31FF\uFF66-\uFF6F\uFF71-\uFF9D",
        ["hangul"] = @"\u1100-\u11FF\u3131-\u318E\uA960-\uA97C\uAC00-\uD7A3\uD7B0-\uD7FB\uFFA0-\uFFDC",
        ["arabic"] = @"\u0600-\u0604\u0606-\u060B\u060D-\u061A\u061C-\u061E\u0620-\u063F\u0641-\u064A\u0656-\u066F\u0671-\u06DC\u06DE-\u06FF\u0750-\u077F\u08A0-\u08FF\uFB50-\uFDFF\uFE70-\uFEFC",
        ["hebrew"] = @"\u0591-\u05C7\u05D0-\u05EA\u05EF-\u05F4\uFB1D-\uFB4F",
        ["thai"] = @"\u0E01-\u0E3A\u0E40-\u0E5B",
        ["devanagari"] = @"\u0900-\u0950\u0955-\u0963\u0966-\u097F\uA8E0-\uA8FF",
        ["whitespace"] = @"\s",
        ["punctuation"] = @"\p{P}",
        ["hexdigit"] = @"0-9A-Fa-f\uFF10-\uFF19\uFF21-\uFF26\uFF41-\uFF46",
        ["control"] = @"\p{Cc}",
        ["titlecase"] = @"\p{Lt}",
        ["assigned"] = @"\P{Cn}",
        ["emoji"] = @"#*0-9\u00A9\u00AE\u203C\u2049\u2122\u2139\u2194-\u2199\u21A9-\u21AA\u231A-\u231B\u2328\u23CF\u23E9-\u23F3\u23F8-\u23FA\u24C2\u25AA-\u25AB\u25B6\u25C0\u25FB-\u25FE\u2600-\u27BF\u2934-\u2935\u2B05-\u2B07\u2B1B-\u2B1C\u2B50\u2B55\u3030\u303D\u3297\u3299",
        ["ideographic"] = @"\u3006\u3007\u3021-\u3029\u3038-\u303A\u3400-\u4DBF\u4E00-\u9FFF\uF900-\uFAFF",
        ["alphabetic"] = @"\p{L}\p{Nl}",
        ["alpha"] = @"\p{L}\p{Nl}",
        ["letter"] = @"\p{L}",
        ["digit"] = @"\p{Nd}",
        ["lowercase"] = @"\p{Ll}",
        ["uppercase"] = @"\p{Lu}",
        ["alnum"] = @"\p{L}\p{Nl}\p{Nd}",
    };

    private static readonly Dictionary<string, string> Blocks = new(StringComparer.OrdinalIgnoreCase)
    {
        ["basiclatin"] = @"\u0000-\u007F", ["latin1supplement"] = @"\u0080-\u00FF", ["latinextendeda"] = @"\u0100-\u017F",
        ["latinextendedb"] = @"\u0180-\u024F", ["greek"] = @"\u0370-\u03FF", ["greekandcoptic"] = @"\u0370-\u03FF",
        ["cyrillic"] = @"\u0400-\u04FF", ["hebrew"] = @"\u0590-\u05FF", ["arabic"] = @"\u0600-\u06FF", ["devanagari"] = @"\u0900-\u097F",
        ["thai"] = @"\u0E00-\u0E7F", ["generalpunctuation"] = @"\u2000-\u206F", ["currencysymbols"] = @"\u20A0-\u20CF",
        ["arrows"] = @"\u2190-\u21FF", ["mathematicaloperators"] = @"\u2200-\u22FF", ["miscellaneoussymbols"] = @"\u2600-\u26FF",
        ["dingbats"] = @"\u2700-\u27BF", ["cjksymbolsandpunctuation"] = @"\u3000-\u303F", ["hiragana"] = @"\u3040-\u309F",
        ["katakana"] = @"\u30A0-\u30FF", ["cjkunifiedideographs"] = @"\u4E00-\u9FFF", ["hangulsyllables"] = @"\uAC00-\uD7AF",
        ["halfwidthandfullwidthforms"] = @"\uFF00-\uFFEF",
    };

    private static readonly Dictionary<string, string> Exact = new(StringComparer.Ordinal)
    {
        ["javaLetter"] = @"\p{L}\p{Nl}", ["javaDigit"] = @"\p{Nd}", ["javaLetterOrDigit"] = @"\p{L}\p{Nl}\p{Nd}",
        ["javaAlphabetic"] = @"\p{L}\p{Nl}", ["javaSpaceChar"] = @"\p{Z}", ["javaTitleCase"] = @"\p{Lt}", ["javaISOControl"] = @"\p{Cc}",
        ["javaDefined"] = @"\P{Cn}", ["javaJavaIdentifierStart"] = @"\p{L}\p{Nl}\p{Sc}\p{Pc}",
        ["javaJavaIdentifierPart"] = @"\p{L}\p{Nl}\p{Sc}\p{Pc}\p{Nd}\p{Mn}\p{Mc}\p{Cf}",
        ["all"] = @"\u0000-\uFFFF", ["L1"] = @"\u0000-\u00FF", ["LD"] = @"\p{L}\p{Nd}", ["LC"] = @"\p{L}",
    };

    private static readonly HashSet<string> Categories = new() { "L", "Lu", "Ll", "Lt", "Lm", "Lo", "M", "Mn", "Mc", "Me", "N", "Nd", "Nl", "No", "P", "Pc", "Pd", "Ps", "Pe", "Pi", "Pf", "Po", "S", "Sm", "Sc", "Sk", "So", "Z", "Zs", "Zl", "Zp", "C", "Cc", "Cf", "Cs", "Co", "Cn" };
    private static readonly HashSet<string> Posix = new() { "Lower", "Upper", "ASCII", "Alpha", "Digit", "Alnum", "Punct", "Graph", "Print", "Blank", "Cntrl", "XDigit", "Space" };

    private struct Flags { public bool I, U, BigU, S, D, X; }

    private readonly string p;
    private readonly bool manualFold;
    private readonly StringBuilder sb;
    private readonly Stack<Flags> stack = new();
    private Flags f;
    private int i;

    private Wide15MRegex(string pattern)
    {
        p = pattern;
        sb = new StringBuilder(pattern.Length + 32);
        manualFold = AnyFlag.IsMatch(pattern) && !HardFold.IsMatch(pattern);
    }

    private static StringException Bad(string text, int index, string pattern) =>
        new($"Invalid regex: {text} near index {index}\n{pattern}" + (index < pattern.Length ? "\n" + new string(' ', index) + "^" : ""));

    internal static string Translate(string pattern)
    {
        if (string.IsNullOrEmpty(pattern)) return pattern;
        if (pattern.IndexOfAny(new[] { '\\', '.', '[', '{', '(' }) < 0) return pattern;
        return new Wide15MRegex(pattern).Run();
    }

    private bool Folding => manualFold && f.I;

    private static string Esc(int c) => @"\u" + c.ToString("X4", CultureInfo.InvariantCulture);

    private string Atom(int c) => Folding && c < 128 && char.IsAsciiLetter((char)c)
        ? "[" + char.ToLowerInvariant((char)c) + char.ToUpperInvariant((char)c) + "]" : null;

    private string Run()
    {
        while (i < p.Length)
        {
            var c = p[i];
            if (f.X)
            {
                if (char.IsWhiteSpace(c)) { sb.Append(c); i++; continue; }
                if (c == '#')
                {
                    var e = p.IndexOf('\n', i);
                    if (e < 0) e = p.Length;
                    sb.Append(p, i, e - i);
                    i = e;
                    continue;
                }
            }
            switch (c)
            {
                case '\\': Escape(); break;
                case '.':
                    sb.Append(f.S || f.D ? "." : @"[^\n\r\u0085\u2028\u2029]");
                    i++;
                    break;
                case '[':
                {
                    var start = i;
                    var text = Class();
                    if (text == null) { sb.Append(p, start, p.Length - start); i = p.Length; }
                    else sb.Append(text);
                    break;
                }
                case '{': Braces(); break;
                case '(': Group(); break;
                case ')':
                    if (stack.Count > 0) f = stack.Pop();
                    sb.Append(c);
                    i++;
                    break;
                default:
                    sb.Append(Atom(c) ?? c.ToString());
                    i++;
                    break;
            }
        }
        return sb.ToString();
    }

    private void Braces()
    {
        var j = i + 1;
        var d = j;
        while (j < p.Length && char.IsAsciiDigit(p[j])) j++;
        if (j == d) throw Bad("Illegal repetition", d, p);
        if (j < p.Length && p[j] == ',')
        {
            j++;
            while (j < p.Length && char.IsAsciiDigit(p[j])) j++;
        }
        if (j >= p.Length || p[j] != '}') throw Bad("Unclosed counted closure", j, p);
        var span = p.Substring(d, j - d).Split(',');
        if (span.Length == 2 && span[1].Length > 0 && long.TryParse(span[0], out var min) && long.TryParse(span[1], out var max) && max < min)
            throw Bad("Illegal repetition range", j, p);
        sb.Append(p, i, j - i + 1);
        i = j + 1;
    }

    private void Group()
    {
        var m = FlagGroup.Match(p, i);
        if (m.Success && m.Groups[1].Length + m.Groups[2].Length > 0)
        {
            var scoped = m.Groups[3].Value == ":";
            if (scoped) stack.Push(f);
            string on = m.Groups[1].Value, off = m.Groups[2].Value;
            Set(on, true);
            Set(off, false);
            if (manualFold) { on = on.Replace("i", ""); off = off.Replace("i", ""); }
            var set = on + (off.Length > 0 ? "-" + off : "");
            if (scoped) sb.Append("(?").Append(set).Append(':');
            else if (set.Length > 0) sb.Append("(?").Append(set).Append(')');
            i += m.Length;
            return;
        }
        stack.Push(f);
        sb.Append('(');
        i++;
        if (i < p.Length && p[i] == '?')
        {
            sb.Append('?');
            i++;
            if (i < p.Length && p[i] is ':' or '=' or '!' or '>') sb.Append(p[i++]);
            else if (i + 1 < p.Length && p[i] == '<' && p[i + 1] is not ('=' or '!'))
            {
                var e = p.IndexOf('>', i);
                if (e > 0) { sb.Append(p, i, e - i + 1); i = e + 1; }
            }
        }
    }

    private void Set(string flags, bool on)
    {
        foreach (var c in flags)
            switch (c)
            {
                case 'i': f.I = on; break;
                case 'u': f.U = on; break;
                case 'U': f.BigU = on; f.U = on; break;
                case 's': f.S = on; break;
                case 'd': f.D = on; break;
                case 'x': f.X = on; break;
            }
    }

    private string Predefined(char n) => n switch
    {
        'w' => f.BigU ? @"\w" : W,
        'W' => f.BigU ? @"\W" : NotW,
        'd' => f.BigU ? @"\d" : D,
        'D' => f.BigU ? @"\D" : NotD,
        's' => f.BigU ? @"\s" : S,
        'S' => f.BigU ? @"\S" : NotS,
        'h' => H,
        'H' => NotH,
        'v' => V,
        'V' => NotV,
        _ => null
    };

    // Reads a property at p[at] == '\\'. Returns class body text, or null to keep it as written.
    private string Property(int at, out int len, out bool negated)
    {
        len = 2;
        negated = p[at + 1] == 'P';
        if (at + 2 >= p.Length) return null;
        string name;
        if (p[at + 2] == '{')
        {
            var e = p.IndexOf('}', at + 3);
            if (e < 0) return null;
            name = p.Substring(at + 3, e - at - 3);
            len = e - at + 1;
        }
        else if (char.IsAsciiLetter(p[at + 2])) { name = p[at + 2].ToString(); len = 3; }
        else return null;

        var body = Body(name);
        if (body == null) throw Bad("Unknown character property name {" + name + "}", at + len - 1, p);
        if (body == "keep") return null;
        return body;
    }

    private string Body(string name)
    {
        if (Folding && name is "Lu" or "Ll" or "Lt" or "IsLu" or "IsLl") return @"\p{Lu}\p{Ll}\p{Lt}";
        if (Folding && name is "Lower" or "Upper") return "a-zA-Z";
        if (Categories.Contains(name)) return @"\p{" + name + "}";
        if (Exact.TryGetValue(name, out var b)) return b;
        if (Posix.Contains(name))
        {
            if (f.BigU)
                switch (name)
                {
                    case "Alpha": return @"\p{L}\p{Nl}";
                    case "Digit": return @"\p{Nd}";
                    case "Alnum": return @"\p{L}\p{Nl}\p{Nd}";
                    case "Lower": return @"\p{Ll}";
                    case "Upper": return @"\p{Lu}";
                    case "Space": return @"\s";
                    case "Punct": return @"\p{P}";
                    case "Cntrl": return @"\p{Cc}";
                }
            return "keep";
        }
        if (name is "javaLowerCase" or "javaUpperCase" or "javaWhitespace") return "keep";
        var eq = name.IndexOf('=');
        if (eq > 0)
        {
            string key = name.Substring(0, eq), val = name.Substring(eq + 1);
            if (key is "sc" or "script") return Props.TryGetValue(Norm(val), out b) ? b : "keep";
            if (key is "blk" or "block") return Blocks.TryGetValue(Norm(val), out b) ? b : "keep";
            if (key is "gc" or "general_category") return Categories.Contains(val) ? @"\p{" + val + "}" : Exact.GetValueOrDefault(val) ?? "keep";
            return "keep";
        }
        if (name.StartsWith("Is", StringComparison.Ordinal) && name.Length > 2)
        {
            var rest = name.Substring(2);
            if (Categories.Contains(rest)) return @"\p{" + rest + "}";
            if (Exact.TryGetValue(rest, out b)) return b;
            return Props.TryGetValue(Norm(rest), out b) ? b : "keep";
        }
        if (name.StartsWith("In", StringComparison.Ordinal) && name.Length > 2)
            return Blocks.TryGetValue(Norm(name.Substring(2)), out b) ? b : @"\p{Is" + name.Substring(2) + "}";
        if (name.StartsWith("java", StringComparison.Ordinal)) return "keep";
        return null;
    }

    private static string Norm(string s) => s.Replace("_", "").Replace("-", "").Replace(" ", "");

    private static string Negate(string body)
    {
        if (body.Length > 3 && body[0] == '\\' && body[1] is 'p' or 'P' && body.IndexOf('\\', 1) < 0)
            return "\\" + (body[1] == 'p' ? "P" : "p") + body.Substring(2);
        if (body == @"\s") return @"\S";
        return null;
    }

    // Reads one escaped character; returns -1 when it is not a single literal.
    private int Unit(int at, out int len)
    {
        len = 1;
        var c = p[at];
        if (c != '\\') return c;
        if (at + 1 >= p.Length) return -1;
        var n = p[at + 1];
        len = 2;
        switch (n)
        {
            case 'n': return '\n';
            case 'r': return '\r';
            case 't': return '\t';
            case 'f': return '\f';
            case 'a': return 7;
            case 'e': return 27;
            case 'c':
                if (at + 2 < p.Length) { len = 3; return p[at + 2] ^ 64; }
                return -1;
            case 'u':
                if (at + 6 <= p.Length && int.TryParse(p.AsSpan(at + 2, 4), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var u)) { len = 6; return u; }
                return -1;
            case 'x':
                if (at + 4 <= p.Length && int.TryParse(p.AsSpan(at + 2, 2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var x)) { len = 4; return x; }
                return -1;
            case '0':
            {
                var j = at + 2;
                var v = 0;
                var max = j < p.Length && p[j] is >= '0' and <= '3' ? 3 : 2;
                while (max-- > 0 && j < p.Length && p[j] is >= '0' and <= '7') v = v * 8 + (p[j++] - '0');
                if (j == at + 2) return -1;
                len = j - at;
                return v;
            }
        }
        return char.IsAsciiLetterOrDigit(n) ? -1 : n;
    }

    private void Escape()
    {
        if (i + 1 >= p.Length) { sb.Append('\\'); i++; return; }
        var n = p[i + 1];
        var pre = Predefined(n);
        if (pre != null)
        {
            sb.Append(pre.Length == 2 ? pre : "[" + pre + "]");
            i += 2;
            return;
        }
        switch (n)
        {
            case 'b' when !f.BigU:
                sb.Append($"(?:(?<={Word})(?!{Word})|(?<!{Word})(?={Word}))");
                i += 2;
                return;
            case 'B' when !f.BigU:
                sb.Append($"(?:(?<={Word})(?={Word})|(?<!{Word})(?!{Word}))");
                i += 2;
                return;
            case 'R':
                sb.Append(@"(?>\r\n|[").Append(V).Append("])");
                i += 2;
                return;
            case 'X':
                sb.Append(@"(?:\r\n|(?:[\uD800-\uDBFF][\uDC00-\uDFFF]|[\s\S])[\p{Mn}\p{Me}\p{Mc}\u200D]*)");
                i += 2;
                return;
            case 'p' or 'P':
            {
                var body = Property(i, out var len, out var neg);
                if (body == null) sb.Append(p, i, len);
                else sb.Append(neg ? "[^" : "[").Append(body).Append(']');
                i += len;
                return;
            }
            case 'k':
            {
                var e = p.IndexOf('>', i);
                var len = e < 0 ? 2 : e - i + 1;
                sb.Append(p, i, len);
                i += len;
                return;
            }
        }
        var u = Unit(i, out var size);
        if (u >= 0)
        {
            var folded = Atom(u);
            if (folded != null) sb.Append(folded);
            else if (n is '0' or 'e') sb.Append(Esc(u));
            else sb.Append(p, i, size);
            i += size;
            return;
        }
        if (char.IsAsciiLetter(n) && "bBAzZGEQ".IndexOf(n) < 0 && !"uxcN".Contains(n))
            throw Bad("Illegal/unsupported escape sequence", i + 1, p);
        sb.Append(p, i, 2);
        i += 2;
    }

    // ---------- character classes ----------

    private static string FoldRange(int lo, int hi)
    {
        var extra = new StringBuilder();
        void Add(int a, int b, int shift)
        {
            int x = global::System.Math.Max(lo, a), y = global::System.Math.Min(hi, b);
            if (x <= y) extra.Append(Esc(x + shift)).Append('-').Append(Esc(y + shift));
        }
        Add('a', 'z', -32);
        Add('A', 'Z', 32);
        return extra.ToString();
    }

    // Returns a .NET expression matching one character, or null when the class is unterminated.
    private string Class()
    {
        i++;
        var negated = i < p.Length && p[i] == '^';
        if (negated) i++;
        var terms = new List<string>();
        var body = new StringBuilder();
        var alts = new List<string>();
        var first = true;

        string Flush()
        {
            string t = null;
            if (alts.Count == 0) t = body.Length > 0 ? "[" + body + "]" : null;
            else
            {
                if (body.Length > 0) alts.Insert(0, "[" + body + "]");
                t = alts.Count == 1 ? alts[0] : "(?:" + string.Join("|", alts) + ")";
            }
            body.Clear();
            alts.Clear();
            return t;
        }

        while (true)
        {
            if (i >= p.Length) return null;
            var c = p[i];
            if (c == ']' && !first) { i++; break; }
            first = false;
            if (f.X && char.IsWhiteSpace(c)) { i++; continue; }
            if (c == '[')
            {
                var inner = Class();
                if (inner == null) return null;
                alts.Add(inner);
                continue;
            }
            if (c == '&' && i + 1 < p.Length && p[i + 1] == '&')
            {
                var t = Flush();
                if (t != null) terms.Add(t);
                i += 2;
                continue;
            }
            if (c == '\\' && i + 1 < p.Length)
            {
                var n = p[i + 1];
                var pre = Predefined(n);
                if (pre != null) { body.Append(pre); i += 2; continue; }
                if (n is 'p' or 'P')
                {
                    var prop = Property(i, out var len, out var neg);
                    if (prop == null) body.Append(p, i, len);
                    else if (!neg) body.Append(prop);
                    else if (Negate(prop) is { } inv) body.Append(inv);
                    else alts.Add("[^" + prop + "]");
                    i += len;
                    continue;
                }
            }
            var lo = Unit(i, out var size);
            if (lo < 0)
            {
                if (c == '\\' && i + 1 < p.Length && char.IsAsciiLetter(p[i + 1]) && !"uxcN".Contains(p[i + 1]))
                    throw Bad("Illegal/unsupported escape sequence", i + 1, p);
                body.Append(p, i, size);
                i += size;
                continue;
            }
            i += size;
            var hi = lo;
            if (i + 1 < p.Length && p[i] == '-' && p[i + 1] is not (']' or '['))
            {
                var end = Unit(i + 1, out var size2);
                if (end >= 0)
                {
                    if (end < lo) throw Bad("Illegal character range", i + 1, p);
                    hi = end;
                    i += 1 + size2;
                }
            }
            body.Append(Plain(lo));
            if (hi != lo) body.Append('-').Append(Plain(hi));
            if (Folding) body.Append(FoldRange(lo, hi));
        }
        var last = Flush();
        if (last != null) terms.Add(last);
        if (terms.Count == 0) return negated ? @"[\s\S]" : "(?!)";
        string all;
        if (terms.Count == 1) all = terms[0];
        else all = "(?:" + string.Concat(terms.Take(terms.Count - 1).Select(t => "(?=" + t + ")")) + terms[^1] + ")";
        if (!negated) return all;
        if (all[0] == '[') return "[^" + all.Substring(1);
        return "(?:(?!" + all + @")[\s\S])";
    }

    private static string Plain(int c) => c < 128 && char.IsAsciiLetterOrDigit((char)c) ? ((char)c).ToString() : Esc(c);

    // .NET numbers named groups after unnamed ones; Java numbers them in order.
    internal static int[] GroupOrder(string pattern)
    {
        if (pattern == null || !pattern.Contains("(?<")) return null;
        var named = new List<bool>();
        var depth = 0;
        for (var k = 0; k < pattern.Length; k++)
        {
            var c = pattern[k];
            if (c == '\\') { k++; continue; }
            if (c == '[') { depth++; if (k + 1 < pattern.Length && pattern[k + 1] == '^') k++; if (k + 1 < pattern.Length && pattern[k + 1] == ']') k++; continue; }
            if (depth > 0) { if (c == ']') depth--; continue; }
            if (c != '(') continue;
            if (k + 1 >= pattern.Length || pattern[k + 1] != '?') named.Add(false);
            else if (k + 3 < pattern.Length && pattern[k + 2] == '<' && pattern[k + 3] is not ('=' or '!')) named.Add(true);
        }
        var plain = named.Count(x => !x);
        if (plain == 0 || plain == named.Count) return null;
        var map = new int[named.Count + 1];
        int a = 1, b = plain + 1;
        for (var k = 0; k < named.Count; k++) map[k + 1] = named[k] ? b++ : a++;
        return map;
    }

    internal static string Renumber(string translated, int[] map) =>
        map == null ? translated : Regex.Replace(translated, @"\\(\\|[1-9][0-9]*)", m =>
        {
            var g = m.Groups[1].Value;
            return g != "\\" && int.TryParse(g, out var n) && n < map.Length ? @"\k<" + map[n] + ">" : m.Value;
        });

    // Error positions must refer to the pattern as written.
    internal static ArgumentException Original(string pattern, ArgumentException e)
    {
        try { _ = new Regex(JavaRegexClasses.Translate(pattern)); }
        catch (ArgumentException o) { return o; }
        return e;
    }
}

internal static partial class JavaRegexClasses
{
    internal static string CodePoints(string pattern) => TranslateCodePoints(OrgCCompat.Unquote(pattern));
}
