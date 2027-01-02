using X = System.Xml;
using Seq = System.Collections.Generic;

namespace Apex.System;

public class XmlException : Exception
{
    public XmlException() { }
    public XmlException(string message) : base(message) { }
    public XmlException(global::System.Exception inner) : base(inner) { }
    public XmlException(string message, global::System.Exception inner) : base(message, inner) { }
}

internal static class ApexXml
{
    public const string XmlUri = "http://www.w3.org/XML/1998/namespace";
    public const int MaxDepth = 50;

    public static T Arg<T>(T value, int n = 1) where T : class =>
        value ?? throw new NullPointerException("Argument " + n + " cannot be null");

    public static string OrNull(string value) => string.IsNullOrEmpty(value) ? null : value;

    public static string EscapeText(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public static string EscapeAttr(string s) => EscapeText(s).Replace("\"", "&quot;");

    public static string DomText(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;");

    public static string DomAttr(string s) => DomText(s).Replace("\"", "&quot;").Replace("\n", "&#10;").Replace("\t", "&#9;").Replace("\r", "&#13;");

    public static string QName(string prefix, string local) => string.IsNullOrEmpty(prefix) ? local : prefix + ":" + local;
}

public static class Dom
{
    public enum XmlNodeType { COMMENT, ELEMENT, TEXT }

    internal sealed class Tree
    {
        private int generated;

        public string GeneratePrefix(XmlNode scope)
        {
            while (true)
            {
                var prefix = "ns" + generated++;
                if (scope == null || Lookup(scope, prefix) == null) return prefix;
            }
        }

        public XmlNode Create(XmlNode parent, string name, string ns, string prefix)
        {
            ApexXml.Arg(name);
            if (ns == null && prefix != null) throw new XmlException("Prefix cannot be specified if namespace is not specified");
            var e = new XmlNode(this, XmlNodeType.ELEMENT, parent) { Name = name, Ns = ns };
            if (ns == null) return e;
            if (ns == "")
            {
                if (!string.IsNullOrEmpty(prefix)) e.Declare(prefix, "");
                return e;
            }
            prefix ??= (parent == null ? null : PrefixFor(parent, ns, true)) ?? GeneratePrefix(parent);
            e.Prefix = prefix;
            if (parent == null || Lookup(parent, prefix) != ns) e.Declare(prefix, ns);
            return e;
        }

        public XmlNode Import(Seq.List<XmlScanner.Event> events)
        {
            XmlNode root = null, cur = null;
            foreach (var ev in events)
            {
                switch (ev.Tag)
                {
                    case XmlTag.START_ELEMENT:
                        var e = new XmlNode(this, XmlNodeType.ELEMENT, cur) { Name = ev.Local, Ns = ApexXml.OrNull(ev.Ns), Prefix = ev.Prefix };
                        foreach (var (p, uri) in ev.Declared) e.Declare(p, uri);
                        foreach (var a in ev.Attrs)
                        {
                            var p = a.Prefix == "xml" ? e.BindPrefix(a.Ns) : a.Prefix;
                            e.AddAttr(new Attr { Prefix = p, Key = a.Local, Ns = a.Ns, Value = a.Value });
                        }
                        if (cur == null) root = e; else cur.Kids.Add(e);
                        cur = e;
                        break;
                    case XmlTag.END_ELEMENT:
                        cur = cur.Parent;
                        break;
                    case XmlTag.CHARACTERS:
                        cur.Kids.Add(new XmlNode(this, XmlNodeType.TEXT, cur) { Text = ev.Text });
                        break;
                    case XmlTag.COMMENT when cur != null:
                        cur.Kids.Add(new XmlNode(this, XmlNodeType.COMMENT, cur) { Text = ev.Text });
                        break;
                }
            }
            return root;
        }
    }

    internal sealed class Attr
    {
        public string Prefix, Key, Ns, Value;
    }

    private static string Lookup(XmlNode scope, string prefix)
    {
        for (var e = scope; e != null; e = e.Parent)
        {
            if (e.Decls == null) continue;
            foreach (var (p, uri) in e.Decls) if (p == prefix) return uri;
        }
        return null;
    }

    private static string PrefixFor(XmlNode scope, string ns, bool allowDefault)
    {
        var seen = new HashSet<string>();
        for (var e = scope; e != null; e = e.Parent)
        {
            if (e.Decls == null) continue;
            foreach (var (p, uri) in e.Decls)
            {
                if (seen.Add(p) && uri == ns && (allowDefault || p != "")) return p;
            }
        }
        return null;
    }

    internal static void Write(XmlNode node, StringBuilder sb, string defaultNs, int depth = 0)
    {
        if (node == null) return;
        if (depth > 1000) throw new LimitException("Maximum stack depth reached: 2");
        switch (node.Type)
        {
            case XmlNodeType.TEXT:
                sb.Append(ApexXml.DomText(node.Text));
                return;
            case XmlNodeType.COMMENT:
                sb.Append("<!--").Append(node.Text).Append("-->");
                return;
        }

        var name = ApexXml.QName(node.Prefix, node.Name);
        sb.Append('<').Append(name);
        if (node.Attrs != null)
        {
            foreach (var a in node.Attrs)
                sb.Append(' ').Append(ApexXml.QName(a.Prefix, a.Key)).Append("=\"").Append(ApexXml.DomAttr(a.Value)).Append('"');
        }
        if (node.Decls != null)
        {
            foreach (var (p, uri) in node.Decls)
            {
                sb.Append(' ').Append(p == "" ? "xmlns" : "xmlns:" + p).Append("=\"").Append(ApexXml.DomAttr(uri)).Append('"');
                if (p == "") defaultNs = uri;
            }
        }
        if (node.Ns == "" && defaultNs != "")
            throw new XmlException($"Illegal State: start tag can not be written in empty default namespace as default namespace is currently bound to '{defaultNs}'");

        if (node.Kids == null || node.Kids.Count == 0)
        {
            sb.Append(" />");
            return;
        }
        sb.Append('>');
        foreach (var child in node.Kids) Write(child, sb, defaultNs, depth + 1);
        sb.Append("</").Append(name).Append('>');
    }

    public class Document
    {
        private readonly Tree tree = new();
        private XmlNode root;

        public void load(string xml)
        {
            ApexXml.Arg(xml);
            if (root != null) throw new XmlException("Root element already created");
            // Salesforce's parser tolerates a lone '<' at the end of the input.
            if (xml.EndsWith('<') && xml.Length > 1 && xml[..^1].TrimEnd().EndsWith('>')) xml = xml[..^1];
            root = tree.Import(XmlScanner.Scan(xml, true, true, out _));
        }

        public XmlNode createRootElement(string name, string @namespace, string prefix)
        {
            ApexXml.Arg(name);
            if (root != null) throw new XmlException("Root element already created");
            return root = tree.Create(null, name, @namespace, prefix);
        }

        public XmlNode getRootElement() => root;

        public string toXmlString()
        {
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            Write(root, sb, "");
            return sb.ToString();
        }

        public string toString() => "Document[]";
        public override string ToString() => toString();
    }

    public class XmlNode
    {
        private readonly Tree tree;
        internal readonly XmlNodeType Type;
        internal readonly XmlNode Parent;
        internal string Name, Ns, Text;
        internal string Prefix = "";
        internal Seq.List<Attr> Attrs;
        internal Seq.List<(string prefix, string uri)> Decls;
        private Seq.List<XmlNode> kids;

        internal XmlNode(Tree tree, XmlNodeType type, XmlNode parent)
        {
            this.tree = tree;
            Type = type;
            Parent = parent;
        }

        internal Seq.List<XmlNode> Kids => kids ??= new();
        private IEnumerable<XmlNode> Children => kids ?? Enumerable.Empty<XmlNode>();
        private IEnumerable<XmlNode> Elements => Children.Where(c => c != null && c.Type == XmlNodeType.ELEMENT);

        private void Require(string message)
        {
            if (Type != XmlNodeType.ELEMENT) throw new XmlException(message);
        }

        internal void AddAttr(Attr a) => (Attrs ??= new()).Add(a);

        internal void Declare(string prefix, string ns)
        {
            Decls ??= new();
            var k = Decls.FindIndex(d => d.prefix == prefix);
            if (k >= 0) Decls[k] = (prefix, ns); else Decls.Add((prefix, ns));
        }

        internal string BindPrefix(string ns)
        {
            var prefix = PrefixFor(this, ns, false);
            if (prefix == null)
            {
                prefix = tree.GeneratePrefix(this);
                Declare(prefix, ns);
            }
            return prefix;
        }

        internal string Serialize()
        {
            Require("Operation requires an ELEMENT node");
            var sb = new StringBuilder();
            Write(this, sb, "");
            return sb.ToString();
        }

        public XmlNodeType getNodeType() => Type;
        public string getName() => Name;
        public string MxName() => getName();
        public string getNamespace() => ApexXml.OrNull(Ns);
        public XmlNode getParent() => Parent;

        public string getText() => Type != XmlNodeType.ELEMENT ? Text
            : string.Concat(Children.Where(c => c != null && c.Type == XmlNodeType.TEXT).Select(c => c.Text));

        private XmlNode Append(XmlNode child)
        {
            Kids.Add(child);
            return child;
        }

        public XmlNode addChildElement(string name, string @namespace, string prefix)
        {
            ApexXml.Arg(name);
            Require("Only ELEMENT nodes can add child Element");
            return Append(tree.Create(this, name, @namespace, prefix));
        }

        public XmlNode addTextNode(string text)
        {
            ApexXml.Arg(text);
            Require("Only ELEMENT nodes can add child nodes");
            return Append(new XmlNode(tree, XmlNodeType.TEXT, this) { Text = text });
        }

        public XmlNode addCommentNode(string text)
        {
            ApexXml.Arg(text);
            Require("Only ELEMENT nodes can add child nodes");
            return Append(new XmlNode(tree, XmlNodeType.COMMENT, this) { Text = text });
        }

        public List<XmlNode> getChildren() => new(Children);

        public List<XmlNode> getChildElements() => new(Elements);

        public XmlNode getChildElement(string name, string @namespace)
        {
            ApexXml.Arg(name);
            return Elements.FirstOrDefault(c => c.Name == name && c.Ns == @namespace);
        }

        public bool removeChild(XmlNode childNode)
        {
            ApexXml.Arg(childNode);
            if (childNode.Parent != this) return false;
            kids?.Remove(childNode);
            return true;
        }

        public XmlNode insertBefore(XmlNode newChild, XmlNode refChild)
        {
            Require("Only ELEMENT nodes can add child nodes");
            var k = refChild == null ? Kids.Count : Kids.IndexOf(refChild);
            if (k < 0) throw new XmlException($"Index: -1, Size: {Kids.Count}");
            Kids.Insert(k, newChild);
            return newChild;
        }

        public void setNamespace(string prefix, string @namespace)
        {
            ApexXml.Arg(prefix);
            ApexXml.Arg(@namespace, 2);
            Require("setNamesapce can only be called on an Element");
            Declare(prefix, @namespace);
        }

        public string getNamespaceFor(string prefix) => ApexXml.OrNull(Lookup(this, ApexXml.Arg(prefix)));

        public string getPrefixFor(string @namespace) => PrefixFor(this, ApexXml.Arg(@namespace), true);

        private Attr Find(string key, string ns)
        {
            ApexXml.Arg(key);
            return Attrs?.FirstOrDefault(a => a.Key == key && a.Ns == (ns ?? ""));
        }

        private Attr At(int index)
        {
            if (index < 0 || index >= getAttributeCount()) throw new XmlException("Illegal Argument: No attribute found at index " + index);
            return Attrs[index];
        }

        private (string value, string ns) Split(string value)
        {
            var colon = value.IndexOf(':');
            if (colon > 0 && colon < value.Length - 1)
            {
                var ns = Lookup(this, value.Substring(0, colon));
                if (!string.IsNullOrEmpty(ns)) return (value.Substring(colon + 1), ns);
            }
            return (value, null);
        }

        public int getAttributeCount() => Attrs?.Count ?? 0;
        public string getAttributeKeyAt(int index) => At(index).Key;
        public string getAttributeKeyNsAt(int index) => ApexXml.OrNull(At(index).Ns);
        public string getAttribute(string key, string keyNamespace) => Find(key, keyNamespace)?.Value;

        public string getAttributeValue(string key, string keyNamespace)
        {
            var a = Find(key, keyNamespace);
            return a == null ? null : Split(a.Value).value;
        }

        public string getAttributeValueNs(string key, string keyNamespace)
        {
            var a = Find(key, keyNamespace);
            return a == null ? null : Split(a.Value).ns;
        }

        public void setAttribute(string key, string value) => setAttributeNs(key, value, null, null);

        public void setAttributeNS(string key, string value, string keyNamespace, string valueNamespace) =>
            setAttributeNs(key, value, keyNamespace, valueNamespace);

        public void setAttributeNs(string key, string value, string keyNamespace, string valueNamespace)
        {
            ApexXml.Arg(key);
            Require("Only ELEMENT nodes can have attributes");
            if (value == null) throw new XmlException("Illegal Argument: local part cannot be \"null\" when creating a QName");
            var a = Find(key, keyNamespace);
            if (a == null)
            {
                var ns = keyNamespace ?? "";
                a = new Attr { Prefix = ns == "" ? "" : BindPrefix(ns), Key = key, Ns = ns };
                AddAttr(a);
            }
            a.Value = valueNamespace == null ? value : BindPrefix(valueNamespace) + ":" + value;
        }

        public bool removeAttribute(string key, string keyNamespace)
        {
            var a = Find(key, keyNamespace);
            return a != null && Attrs.Remove(a);
        }

        private static string Show(IEnumerable<string> items) => items == null ? "null" : "[" + string.Join(", ", items) + "]";

        public string toString() => Describe(0);

        private string Describe(int depth) =>
            $"XMLNode[{Type},{Name ?? "null"},{Ns ?? "null"}," +
            Show(Attrs?.Select(a => "common.apex.api.dom.XmlNode$Attribute@" + a.GetHashCode().ToString("x"))) + "," +
            Show(Decls?.Select(d => "common.apex.api.dom.XmlNode$NamespaceDef@" + d.GetHashCode().ToString("x"))) + "," +
            Show(kids?.Select(k => k == null ? "null" : depth > 100 ? "..." : k.Describe(depth + 1))) + $",{Text ?? "null"},]";

        public override string ToString() => toString();
    }
}

public enum XmlTag
{
    ATTRIBUTE,
    CDATA,
    CHARACTERS,
    COMMENT,
    DTD,
    END_DOCUMENT,
    END_ELEMENT,
    ENTITY_DECLARATION,
    ENTITY_REFERENCE,
    NAMESPACE,
    NOTATION_DECLARATION,
    PROCESSING_INSTRUCTION,
    SPACE,
    START_DOCUMENT,
    START_ELEMENT
}

public static class XmlEnumExtensions
{
    public static int ordinal(this Dom.XmlNodeType value) => (int)value;
    public static string name(this Dom.XmlNodeType value) => value.ToString();
    public static int ordinal(this XmlTag value) => (int)value;
    public static string name(this XmlTag value) => value.ToString();
}

public static class XmlHttpExtensions
{
    public static Dom.Document getBodyDocument(this HttpResponse response) => Parse(response.getBody());
    public static Dom.Document getBodyDocument(this HttpRequest request) => Parse(request.getBody());
    public static void setBodyDocument(this HttpRequest request, Dom.Document doc) => request.setBody(doc.toXmlString());
    public static XmlStreamReader getXmlStreamReader(this HttpResponse response) => new(response.getBody());

    private static Dom.Document Parse(string body)
    {
        var doc = new Dom.Document();
        doc.load(body);
        return doc;
    }
}

public class XmlStreamReader
{
    private readonly string input;
    private Seq.List<XmlScanner.Event> events;
    private int index;
    private string version;
    private bool coalescing;
    private bool namespaceAware = true;

    public XmlStreamReader(string xmlInput)
    {
        input = ApexXml.Arg(xmlInput);
    }

    private XmlScanner.Event Current => (events ??= Parse())[index];

    private Seq.List<XmlScanner.Event> Parse()
    {
        var scanned = XmlScanner.Scan(input, false, namespaceAware, out version);
        var result = new Seq.List<XmlScanner.Event>(scanned.Count);
        foreach (var ev in scanned)
        {
            var cdata = ev.Tag == XmlTag.CDATA;
            if (cdata) ev.Tag = XmlTag.CHARACTERS;
            var prev = result.Count > 0 ? result[^1] : null;
            if (coalescing && ev.Tag == XmlTag.CHARACTERS && prev.Tag == XmlTag.CHARACTERS)
            {
                prev.Text += ev.Text;
                prev.Line = ev.Line;
                prev.Column = ev.Column + (cdata ? 2 : 0);
                continue;
            }
            result.Add(ev);
        }
        return result;
    }

    private void RequireStart(string method)
    {
        if (Current.Tag != XmlTag.START_ELEMENT)
            throw new XmlException(method == null ? "Illegal State: null" : $"Illegal State: Current state is not among the states START_ELEMENT , ATTRIBUTEvalid for {method}()");
    }

    private XmlScanner.Attr AttrAt(int i, string method)
    {
        RequireStart(method);
        return i < 0 || i >= Current.Attrs.Count ? null : Current.Attrs[i];
    }

    private void RequireTag(string what, string method)
    {
        if (!hasName())
            throw new XmlException($"Illegal State: Current {what} {Current.Tag} is not among the states START_ELEMENT, END_ELEMENT, UNKNOWN_EVENT_TYPE, 13 valid for {method}().");
    }

    public int getAttributeCount()
    {
        RequireStart("getAttributeCount");
        return Current.Attrs.Count;
    }

    public string getAttributeLocalName(int index) => AttrAt(index, null)?.Local;
    public string getAttributeNamespace(int index) => ApexXml.OrNull(AttrAt(index, "getAttributeNamespace")?.Ns);
    public string getAttributePrefix(int index) => AttrAt(index, "getAttributePrefix")?.Prefix;
    public string getAttributeType(int index) => AttrAt(index, "getAttributeType") == null ? null : "CDATA";
    public string getAttributeValueAt(int index) => AttrAt(index, "getAttributeValue")?.Value;

    public string getAttributeValue(string namespaceUri, string localName)
    {
        ApexXml.Arg(localName, 2);
        RequireStart("getAttributeValue");
        return Current.Attrs.FirstOrDefault(a => a.Local == localName && (namespaceUri == null || a.Ns == namespaceUri))?.Value;
    }

    public XmlTag getEventType() => Current.Tag;
    public string getLocalName() => hasName() ? Current.Local : null;
    public string getLocation() => "Line: " + Current.Line + " Column: " + Current.Column;
    public string getNamespace() => hasName() ? ApexXml.OrNull(Current.Ns) : null;
    public string getPrefix() => hasName() ? Current.Prefix : null;

    public int getNamespaceCount()
    {
        RequireTag("event state is", "getNamespaceCount");
        return Current.Declared.Count;
    }

    public string getNamespacePrefix(int index)
    {
        RequireTag("state", "getNamespacePrefix");
        if (index < 0 || index >= Current.Declared.Count) throw new NullPointerException("Cannot invoke \"String.equals(Object)\" because \"prefix\" is null");
        return ApexXml.OrNull(Current.Declared[index].prefix);
    }

    public string getNamespaceURIAt(int index)
    {
        RequireTag("state", "getNamespaceURI");
        return index < 0 || index >= Current.Declared.Count ? null : Current.Declared[index].uri;
    }

    public string getNamespaceURI(string prefix)
    {
        ApexXml.Arg(prefix);
        if (prefix == "xml") return ApexXml.XmlUri;
        return Current.Scope.TryGetValue(prefix, out var uri) ? ApexXml.OrNull(uri) : null;
    }

    private void RequirePi()
    {
        if (Current.Tag != XmlTag.PROCESSING_INSTRUCTION)
            throw new XmlException($"Illegal State: Current state of the parser is {Current.Tag} But Expected state is 3");
    }

    public string getPIData()
    {
        RequirePi();
        return Current.Text;
    }

    public string getPITarget()
    {
        RequirePi();
        return Current.Target;
    }

    public string getText()
    {
        if (!hasText())
            throw new XmlException($"Illegal State: Current state {Current.Tag} is not among the statesCHARACTERS, COMMENT, CDATA, SPACE, ENTITY_REFERENCE, DTD valid for getText() ");
        return Current.Text;
    }

    public string getVersion()
    {
        events ??= Parse();
        return version;
    }
    public bool hasName() => isStartElement() || isEndElement();
    public bool hasNext() => Current.Tag != XmlTag.END_DOCUMENT;
    public bool hasText() => Current.Tag is XmlTag.CHARACTERS or XmlTag.CDATA or XmlTag.COMMENT or XmlTag.DTD or XmlTag.SPACE;
    public bool isCharacters() => Current.Tag == XmlTag.CHARACTERS;
    public bool isEndElement() => Current.Tag == XmlTag.END_ELEMENT;
    public bool isStartElement() => Current.Tag == XmlTag.START_ELEMENT;
    public bool isWhiteSpace() => isCharacters() && Current.Text.All(c => c is ' ' or '\t' or '\n' or '\r');
    public bool isWhitespace() => isWhiteSpace();

    public int? next() => hasNext() ? Advance() : null;

    // StAX XMLStreamConstants event codes.
    private int Advance()
    {
        index++;
        return Current.Tag switch
        {
            XmlTag.START_ELEMENT => 1,
            XmlTag.END_ELEMENT => 2,
            XmlTag.PROCESSING_INSTRUCTION => 3,
            XmlTag.CHARACTERS => 4,
            XmlTag.COMMENT => 5,
            XmlTag.END_DOCUMENT => 8,
            XmlTag.DTD => 11,
            _ => 0
        };
    }

    public int nextTag()
    {
        if (!hasNext()) throw new XmlException("No Such Element: END_DOCUMENT reached: no more elements on the stream.");
        while (true)
        {
            var code = Advance();
            if (hasName()) return code;
            if (!isWhiteSpace() && Current.Tag is not (XmlTag.COMMENT or XmlTag.PROCESSING_INSTRUCTION))
                throw new XmlException($"ParseError at [row,col]:[{Current.Line},{Current.Column}] Message: found: {Current.Tag}, expected START_ELEMENT or END_ELEMENT");
        }
    }

    public void setCoalescing(bool returnAsSingleBlock)
    {
        coalescing = returnAsSingleBlock;
        Reparse();
    }

    public void setNamespaceAware(bool isNamespaceAware)
    {
        namespaceAware = isNamespaceAware;
        Reparse();
    }

    private void Reparse()
    {
        if (index == 0) events = null;
    }

    public string toString() => "System.XmlStreamReader[Size=" + input.Length + ", XML='" + (input.Length > 50 ? input.Substring(0, 47) + "..." : input) + "']";
    public override string ToString() => toString();
}

public class XmlStreamWriter
{
    private sealed class Frame
    {
        public string Name;
        public bool Empty;
        public Seq.Dictionary<string, string> Scope;
    }

    private readonly StringBuilder sb = new();
    private readonly Stack<Frame> open = new();
    private readonly Seq.Dictionary<string, string> rootScope = new();
    private Frame pending;
    private bool closed;

    private void Check()
    {
        if (closed) throw new XmlException("Stream already closed");
    }

    private void Flush()
    {
        Check();
        if (pending != null)
        {
            sb.Append(pending.Empty ? "/>" : ">");
            pending = null;
        }
    }

    private Frame Pending(string message)
    {
        Check();
        return pending ?? throw new XmlException(message);
    }

    private Seq.Dictionary<string, string> Scope() => open.Count > 0 ? open.Peek().Scope : rootScope;

    public void close()
    {
        if (!closed)
        {
            Flush();
            closed = true;
        }
    }

    public string getXmlString()
    {
        Check();
        return sb.ToString();
    }

    public void writeStartDocument(string encoding, string version)
    {
        Check();
        var bare = string.IsNullOrEmpty(encoding) && string.IsNullOrEmpty(version);
        sb.Append("<?xml version=\"").Append(string.IsNullOrEmpty(version) ? "1.0" : version).Append('"');
        if (!string.IsNullOrEmpty(encoding)) sb.Append(" encoding=\"").Append(encoding).Append('"');
        sb.Append(bare ? " ?>" : "?>");
    }

    private void Start(string prefix, string localName, string namespaceUri, bool empty)
    {
        ApexXml.Arg(localName, 2);
        Check();
        var scope = new Seq.Dictionary<string, string>(Scope());
        if (prefix == null && namespaceUri != null)
            prefix = scope.FirstOrDefault(kv => kv.Value == namespaceUri).Key ?? throw new XmlException("Prefix cannot be null");
        if (prefix != null && namespaceUri == null) throw new XmlException("Illegal Argument: namesapceURI not specified");
        if (!string.IsNullOrEmpty(prefix)) scope[prefix] = namespaceUri;
        Flush();
        var frame = new Frame { Name = ApexXml.QName(prefix, localName), Empty = empty, Scope = scope };
        sb.Append('<').Append(frame.Name);
        pending = frame;
        if (!empty) open.Push(frame);
    }

    public void writeStartElement(string prefix, string localName, string namespaceUri) => Start(prefix, localName, namespaceUri, false);
    public void writeEmptyElement(string prefix, string localName, string namespaceUri) => Start(prefix, localName, namespaceUri, true);

    public void writeEndElement()
    {
        Flush();
        if (open.Count == 0) throw new XmlException("No element was found to write: ");
        sb.Append("</").Append(open.Pop().Name).Append('>');
    }

    public void writeEndDocument()
    {
        Flush();
        while (open.Count > 0) writeEndElement();
    }

    public void setDefaultNamespace(string uri)
    {
        ApexXml.Arg(uri);
        Check();
        Scope()[""] = uri;
    }

    public void writeDefaultNamespace(string namespaceUri)
    {
        ApexXml.Arg(namespaceUri);
        Namespace(Pending("Illegal State: Namespace Attribute not associated with any element"), "", namespaceUri);
    }

    public void writedefaultNamespace(string namespaceUri) => writeDefaultNamespace(namespaceUri);

    public void writeNamespace(string prefix, string namespaceUri)
    {
        ApexXml.Arg(prefix);
        ApexXml.Arg(namespaceUri, 2);
        Namespace(Pending($"Illegal State: Invalid state: start tag is not opened at writeNamespace({prefix}, {namespaceUri})"), prefix, namespaceUri);
    }

    private void Namespace(Frame frame, string prefix, string uri)
    {
        frame.Scope[prefix] = uri;
        WriteAttr(prefix == "" ? "xmlns" : "xmlns:" + prefix, uri);
    }

    public void writeAttribute(string prefix, string namespaceUri, string localName, string value)
    {
        ApexXml.Arg(localName, 3);
        ApexXml.Arg(value, 4);
        var frame = Pending("Attribute not associated with any element");
        if (prefix != null && namespaceUri == null) throw new XmlException("Illegal Argument: namespaceURI not specified");
        if (prefix == null && namespaceUri != null)
            prefix = frame.Scope.FirstOrDefault(kv => kv.Key != "" && kv.Value == namespaceUri).Key ?? throw new XmlException("Prefix cannot be null");
        else if (prefix == "" && namespaceUri != "") throw new XmlException("prefix cannot be null or empty");
        WriteAttr(ApexXml.QName(prefix, localName), value);
    }

    private void WriteAttr(string name, string value) =>
        sb.Append(' ').Append(name).Append("=\"").Append(ApexXml.EscapeAttr(value)).Append('"');

    public void writeCharacters(string text)
    {
        ApexXml.Arg(text);
        Flush();
        sb.Append(ApexXml.EscapeText(text));
    }

    public void writeCData(string data)
    {
        ApexXml.Arg(data);
        Flush();
        sb.Append("<![CDATA[").Append(data).Append("]]>");
    }

    public void writeComment(string comment)
    {
        ApexXml.Arg(comment);
        Flush();
        sb.Append("<!--").Append(comment).Append("-->");
    }

    public void writeProcessingInstruction(string target, string data)
    {
        ApexXml.Arg(target);
        Flush();
        sb.Append("<?").Append(target);
        if (!string.IsNullOrEmpty(data)) sb.Append(' ').Append(data);
        sb.Append("?>");
    }

    public string toString() => "System.XmlStreamWriter[]";
    public override string ToString() => toString();
}
