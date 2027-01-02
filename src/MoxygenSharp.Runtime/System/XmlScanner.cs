using Seq = System.Collections.Generic;

namespace Apex.System;

// Tokenizer shared by Dom (kXML-style messages and leniency) and XmlStreamReader (Xerces-style messages).
internal sealed class XmlScanner
{
    internal sealed record Attr(string Prefix, string Local, string Ns, string Value);

    internal sealed class Event
    {
        public XmlTag Tag;
        public string Prefix = "";
        public string Local = "";
        public string Ns = "";
        public string Text;
        public string Target;
        public int Line;
        public int Column;
        public Seq.List<Attr> Attrs = new();
        public Seq.List<(string prefix, string uri)> Declared = new();
        public Seq.Dictionary<string, string> Scope = new();
    }

    private const string NsError = "http://www.w3.org/TR/1999/REC-xml-names-19990114#";
    private const string SameEntity = "XML document structures must start and end within the same entity.";

    private readonly string s;
    private readonly bool dom;
    private readonly bool aware;
    private readonly Seq.List<int> lineStarts = new() { 0 };
    private readonly Seq.List<Event> events = new();
    private readonly Seq.List<(string name, int line, Event start)> open = new();
    private int i;
    private int lastStart;
    private string last = "START_DOCUMENT";
    private bool seenRoot;
    private bool inTag;
    public string Version;

    private XmlScanner(string input, bool dom, bool aware)
    {
        s = input;
        this.dom = dom;
        this.aware = aware;
        for (var k = 0; k < s.Length; k++)
        {
            if (s[k] == '\n' || (s[k] == '\r' && (k + 1 == s.Length || s[k + 1] != '\n'))) lineStarts.Add(k + 1);
        }
    }

    public static Seq.List<Event> Scan(string input, bool dom, bool aware, out string version)
    {
        var scanner = new XmlScanner(input, dom, aware);
        scanner.Run();
        version = scanner.Version;
        return scanner.events;
    }

    private (int line, int col) At(int pos)
    {
        var k = lineStarts.BinarySearch(pos);
        if (k < 0) k = ~k - 1;
        return (k + 1, pos - lineStarts[k] + 1);
    }

    private string Seen(int end)
    {
        var from = global::System.Math.Max(0, lastStart - 8);
        return "seen " + (from > 0 ? "..." : "") + s.Substring(from, end - from) + "...";
    }

    private XmlException Kxml(string message, int pos, string cause = "")
    {
        var (l, c) = At(pos);
        if (l > 1) c++;
        return new XmlException($"Failed to parse XML due to: {message} (position: {last} {Seen(pos + 1)} @{l}:{c}) {cause}");
    }

    private XmlException Stax(string message, int pos)
    {
        var (l, c) = At(pos);
        return new XmlException($"ParseError at [row,col]:[{l},{c}] Message: {message}");
    }

    private XmlException Fail(string kxml, int kpos, string stax, int spos) => dom ? Kxml(kxml, kpos) : Stax(stax, spos);

    private string EofDetail()
    {
        if (open.Count == 0) return "no more data available";
        var top = Enumerable.Reverse(open).ToList();
        var tags = string.Concat(top.Select(o => "</" + o.name + ">"));
        var from = string.Join(" and ", top.Select(o => $"start tag <{o.name}> from line {o.line}"));
        return $"no more data available - expected end tag{(open.Count > 1 ? "s" : "")} {tags} to close {from}, parser stopped on {last} {Seen(s.Length)}";
    }

    private XmlException Eof()
    {
        if (!dom) return Stax(open.Count == 0 && !inTag ? "Premature end of file." : SameEntity, s.Length);
        var (l, c) = At(global::System.Math.Max(0, s.Length - 1));
        return new XmlException(open.Count == 0
            ? $"Encountered premature end of XML: no more data available {last} {Seen(s.Length)} @{l}:{c}"
            : $"Encountered premature end of XML: {EofDetail()} @{l}:{c}");
    }

    private static bool Ws(char c) => c is ' ' or '\t' or '\n' or '\r';
    private static bool NameStart(char c) => char.IsLetter(c) || c is '_' or ':' || (c > 127 && !char.IsWhiteSpace(c) && !char.IsPunctuation(c));
    private static bool NameChar(char c) => NameStart(c) || char.IsDigit(c) || c is '-' or '.' or '\u00B7' || c > 127;
    private char Peek() => i < s.Length ? s[i] : throw Eof();
    private bool Has(string t) => string.CompareOrdinal(s, i, t, 0, t.Length) == 0;
    private void SkipWs() { while (i < s.Length && Ws(s[i])) i++; }

    private string Name()
    {
        var b = i;
        while (i < s.Length && NameChar(s[i])) i++;
        return s.Substring(b, i - b);
    }

    private Event Add(XmlTag tag, int pos, string text = null)
    {
        var (l, c) = At(pos);
        var e = new Event { Tag = tag, Line = l, Column = c, Text = text };
        if (open.Count > 0) e.Scope = open[^1].start.Scope;
        events.Add(e);
        return e;
    }

    private void Run()
    {
        if (dom && s.Length == 0) throw new XmlException("Encountered premature end of XML: input contained no data");
        if (i < s.Length && s[i] == '\uFEFF') i++;
        if (dom) SkipWs();
        Add(XmlTag.START_DOCUMENT, 0);
        if (Has("<?xml") && i + 5 < s.Length && Ws(s[i + 5]))
        {
            var end = s.IndexOf("?>", i, StringComparison.Ordinal);
            if (end < 0) throw Eof();
            var m = global::System.Text.RegularExpressions.Regex.Match(s.Substring(i, end - i), "version\\s*=\\s*[\"']([^\"']*)");
            Version = m.Success ? m.Groups[1].Value : "1.0";
            i = end + 2;
            (events[0].Line, events[0].Column) = At(i);
        }

        while (i < s.Length)
        {
            var b = i;
            if (s[i] != '<') { Content(); continue; }
            if (Has("<!--"))
            {
                var end = s.IndexOf("-->", i + 4, StringComparison.Ordinal);
                if (end < 0) throw Unclosed("comment", b + 3);
                Add(XmlTag.COMMENT, end + 3, Normalize(s.Substring(i + 4, end - i - 4)));
                i = end + 3;
                continue;
            }
            if (Has("<?"))
            {
                var end = s.IndexOf("?>", i + 2, StringComparison.Ordinal);
                if (end < 0) throw Unclosed("processing instruction", b + 2);
                i += 2;
                var target = Name();
                SkipWs();
                Add(XmlTag.PROCESSING_INSTRUCTION, end + 2, i < end ? Normalize(s.Substring(i, end - i)) : "").Target = target;
                i = end + 2;
                continue;
            }
            if (Has("<![CDATA["))
            {
                if (open.Count == 0) throw Outside(b);
                var end = s.IndexOf("]]>", i + 9, StringComparison.Ordinal);
                if (end < 0) throw Unclosed("CDATA section", b + 8);
                Add(XmlTag.CDATA, end + 3, Normalize(s.Substring(i + 9, end - i - 9)));
                i = end + 3;
                continue;
            }
            if (Has("<!DOCTYPE") && !seenRoot)
            {
                Doctype();
                continue;
            }
            if (Has("</")) EndTag();
            else StartTag();
        }

        if (open.Count > 0 || !seenRoot) throw Eof();
        events.Add(new Event { Tag = XmlTag.END_DOCUMENT, Line = -1, Column = -1 });
    }

    private XmlException Unclosed(string what, int pos)
    {
        if (!dom) return Eof();
        var (l, c) = At(global::System.Math.Min(pos, s.Length));
        return Kxml($"{what} started on line {l} and column {c} was not closed", s.Length - 1, "caused by: java.io.EOFException: " + EofDetail());
    }

    private XmlException Outside(int pos) => Fail(
        seenRoot ? "start tag not allowed in epilog but got !" : "expected start tag name and not !", pos + 1,
        seenRoot ? "The markup in the document following the root element must be well-formed." : "The markup in the document preceding the root element must be well-formed.", pos + 1);

    private void Doctype()
    {
        var b = i;
        var depth = 0;
        char quote = '\0';
        for (; i < s.Length; i++)
        {
            var c = s[i];
            if (quote != '\0') { if (c == quote) quote = '\0'; }
            else if (c is '"' or '\'') quote = c;
            else if (c == '[') depth++;
            else if (c == ']') depth--;
            else if (c == '>' && depth <= 0) break;
        }
        if (i >= s.Length) throw Eof();
        i++;
        var text = s.Substring(b, i - b);
        var head = text.Contains('[') ? text.Substring(0, text.IndexOf('[')) : text;
        if (!dom && (head.Contains(" SYSTEM") || head.Contains(" PUBLIC"))) throw Stax("ParseError", i);
        Add(XmlTag.DTD, i, text);
    }

    private static string Normalize(string t) => t.IndexOf('\r') < 0 ? t : t.Replace("\r\n", "\n").Replace('\r', '\n');

    private void Content()
    {
        var b = i;
        if (open.Count == 0)
        {
            SkipWs();
            if (i == s.Length || s[i] == '<') return;
            throw seenRoot
                ? Fail("in epilog non whitespace content is not allowed but got " + s[i], i, "Content is not allowed in trailing section.", i)
                : Fail("only whitespace content allowed before start tag and not " + s[i], i, "Content is not allowed in prolog.", i);
        }

        lastStart = b;
        if (s[i] == '&')
        {
            var t = Reference(false);
            Add(XmlTag.CHARACTERS, i, t);
            last = "TEXT";
            return;
        }

        while (i < s.Length && s[i] != '<' && s[i] != '&')
        {
            if (!dom && i > b && s[i] == '\n' && s[i - 1] != '\r' && s.IndexOf('\r', b, i - b) >= 0) break;
            i++;
        }
        var text = s.Substring(b, i - b);
        Add(XmlTag.CHARACTERS, global::System.Math.Min(i + Lookahead(text), s.Length), Normalize(text));
        if (i < s.Length) last = "TEXT";
    }

    private int Lookahead(string text) => Has("</") && text.IndexOf(']') < 0 && (text.IndexOf('\n') < 0 || string.IsNullOrWhiteSpace(text)) ? 2 : 1;

    private string Reference(bool attr)
    {
        var b = i++;
        var c = Peek();
        if (c == '#')
        {
            i++;
            var hex = Peek() == 'x';
            if (hex) i++;
            var d = i;
            while (hex ? Uri.IsHexDigit(Peek()) : char.IsAsciiDigit(Peek())) i++;
            var digits = s.Substring(d, i - d);
            if (s[i] != ';' || digits.Length == 0)
                throw Fail("invalid character reference", i, "A decimal representation must immediately follow the \"&#\" in a character reference.", i);
            var code = digits.Length > 8 ? -1 : Convert.ToInt32(digits, hex ? 16 : 10);
            i++;
            var valid = code is 9 or 10 or 13 or (>= 0x20 and <= 0xD7FF) or (>= 0xE000 and <= 0xFFFD) or (>= 0x10000 and <= 0x10FFFF);
            if (!valid)
            {
                if (!dom) throw Stax($"Character reference \"{s.Substring(b, i - b - 1)}\" is an invalid XML character.", i);
                if (code < 0 || code > 0x10FFFF) throw Kxml("character reference (with decimal value " + digits + ") is invalid", i - 1);
            }
            return code > 0xFFFF ? char.ConvertFromUtf32(code) : ((char)code).ToString();
        }

        if (!NameStart(c))
            throw Fail($"entity reference names can not start with character '{c}'", i, "The entity name must immediately follow the '&' in the entity reference.", i);
        var name = Name();
        if (Peek() != ';')
            throw Fail($"entity reference name can not contain character '{s[i]}'(position:{s[i]})", i, $"The reference to entity \"{name}\" must end with the ';' delimiter.", i);
        i++;
        switch (name)
        {
            case "amp": return "&";
            case "lt": return "<";
            case "gt": return ">";
            case "quot": return "\"";
            case "apos": return "'";
        }
        if (dom && !attr) return name;
        throw Fail($"could not resolve entity named '{name}'", i - 1, $"The entity \"{name}\" was referenced, but not declared.", i);
    }

    private static (string prefix, string local) Split(string n)
    {
        var k = n.IndexOf(':');
        return k < 0 ? ("", n) : (n.Substring(0, k), n.Substring(k + 1));
    }

    private void StartTag()
    {
        var b = i++;
        var c = Peek();
        if (!NameStart(c))
        {
            if (open.Count > 0) throw Fail("unexpected character in markup " + c, i, "The content of elements must consist of well-formed character data or markup.", i);
            if (seenRoot) throw Fail("start tag not allowed in epilog but got " + c, i, "The markup in the document following the root element must be well-formed.", i);
            throw Fail("expected start tag name and not " + c, i, "The markup in the document preceding the root element must be well-formed.", i);
        }
        inTag = true;
        var name = Name();
        if (seenRoot && open.Count == 0)
            throw Fail("start tag not allowed in epilog but got " + name, i - 1, "The markup in the document following the root element must be well-formed.", i - 1);

        var raw = new Seq.List<(string n, string v)>();
        bool empty;
        while (true)
        {
            var before = i;
            SkipWs();
            c = Peek();
            if (c == '>') { i++; empty = false; break; }
            if (c == '/')
            {
                i++;
                if (Peek() != '>') throw Fail("expected > to end empty tag not " + s[i], i, $"Element type \"{name}\" must be followed by either attribute specifications, \">\" or \"/>\".", i);
                i++;
                empty = true;
                break;
            }
            if (!NameStart(c) || (!dom && before == i))
                throw Fail("attribute name must start with name start character not " + c, i, $"Element type \"{name}\" must be followed by either attribute specifications, \">\" or \"/>\".", i);
            var an = Name();
            SkipWs();
            if (Peek() != '=') throw Fail("expected = after attribute name", i, $"Attribute name \"{an}\" associated with an element type \"{name}\" must be followed by the ' = ' character.", i);
            i++;
            SkipWs();
            var q = Peek();
            if (q is not ('"' or '\'')) throw Fail("attribute value must start with quotation or apostrophe not " + q, i, $"Open quote is expected for attribute \"{an}\" associated with an element type \"{name}\".", i);
            i++;
            var v = new StringBuilder();
            while ((c = Peek()) != q)
            {
                if (c == '&') { v.Append(Reference(true)); continue; }
                if (c == '<') throw Fail("Illegal: \"<\" inside attribute value", i, $"The value of attribute \"{an}\" associated with an element type \"{name}\" must not contain the '<' character.", i);
                if (c == '\r' && i + 1 < s.Length && s[i + 1] == '\n') i++;
                v.Append(Ws(c) ? ' ' : c);
                i++;
            }
            i++;
            raw.Add((an, v.ToString()));
        }

        if (open.Count >= ApexXml.MaxDepth) throw new XmlException("Maximum XML nesting depth of " + ApexXml.MaxDepth + " exceeded");
        var e = Add(XmlTag.START_ELEMENT, i);
        e.Scope = new Seq.Dictionary<string, string>(e.Scope);
        if (aware)
        {
            foreach (var (n, v) in raw)
            {
                if (n == "xmlns") { e.Declared.Add(("", v)); e.Scope[""] = v; }
                else if (n.StartsWith("xmlns:", StringComparison.Ordinal)) { e.Declared.Add((n.Substring(6), v)); e.Scope[n.Substring(6)] = v; }
            }
            (e.Prefix, e.Local) = Split(name);
            if (e.Prefix == "") e.Ns = e.Scope.GetValueOrDefault("", "");
            else e.Ns = Bound(e.Scope, e.Prefix) ?? throw Fail("could not determine namespace bound to element prefix " + e.Prefix, i - 1, $"{NsError}ElementPrefixUnbound?{e.Prefix}&{name}", i);
        }
        else e.Local = name;

        foreach (var (n, v) in raw)
        {
            if (aware && (n == "xmlns" || n.StartsWith("xmlns:", StringComparison.Ordinal))) continue;
            var (p, l) = Split(n);
            var ns = "";
            if (aware && p != "")
                ns = Bound(e.Scope, p) ?? throw Fail("could not determine namespace bound to attribute prefix " + p, i - 1, $"{NsError}AttributePrefixUnbound?{name}&{n}&{p}", i);
            if (e.Attrs.Any(a => a.Local == l && (aware ? a.Ns == ns : a.Prefix == p)))
                throw Fail($"duplicated attributes {ns}:{l} and {ns}:{l}", i - 1, $"{NsError}AttributeNotUnique?{name}&{n}", i);
            e.Attrs.Add(new Attr(p, l, ns, v));
        }

        seenRoot = true;
        inTag = false;
        lastStart = b;
        if (empty)
        {
            events.Add(End(e, e.Line, e.Column));
            last = "END_TAG";
        }
        else
        {
            open.Add((name, At(b).line, e));
            last = "START_TAG";
        }
    }

    private static string Bound(Seq.Dictionary<string, string> scope, string p) =>
        p == "xml" ? ApexXml.XmlUri : scope.GetValueOrDefault(p);

    private void EndTag()
    {
        var b = i;
        i += 2;
        if (open.Count == 0)
        {
            if (seenRoot) throw Fail("end tag not allowed in epilog but got /", b + 1, "The markup in the document following the root element must be well-formed.", i);
            throw Fail("expected start tag name and not /", b + 1, "The markup in the document preceding the root element must be well-formed.", b + 1);
        }
        var name = Name();
        var after = i;
        SkipWs();
        if (Peek() != '>') throw Fail("expected > to finsh end tag not " + s[i], i, $"The end-tag for element type \"{name}\" must end with a '>' delimiter.", i);
        i++;
        var top = open[^1];
        if (top.name != name)
            throw Fail($"end tag name </{name}> must be the same as start tag <{top.name}> from line {top.line}", i - 1, $"The element type \"{top.name}\" must be terminated by the matching end-tag \"</{top.name}>\".", after - 1);
        open.RemoveAt(open.Count - 1);
        var (l, c) = At(i);
        events.Add(End(top.start, l, c));
        lastStart = b;
        last = "END_TAG";
    }

    private static Event End(Event start, int line, int column) => new()
    {
        Tag = XmlTag.END_ELEMENT, Prefix = start.Prefix, Local = start.Local, Ns = start.Ns,
        Declared = start.Declared, Scope = start.Scope, Line = line, Column = column
    };
}
