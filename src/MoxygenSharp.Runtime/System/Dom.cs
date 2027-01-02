using System.IO;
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
    public const string XmlnsUri = "http://www.w3.org/2000/xmlns/";
    public const string XmlUri = "http://www.w3.org/XML/1998/namespace";
    public const int MaxDepth = 50;

    public static X.XmlReaderSettings Settings() => new()
    {
        DtdProcessing = X.DtdProcessing.Parse,
        XmlResolver = null,
        MaxCharactersFromEntities = 1_000_000,
        IgnoreWhitespace = false
    };

    public static string Require(string value, string what) =>
        value ?? throw new XmlException(what + " cannot be null");

    public static string Name(string value, string what)
    {
        Require(value, what);
        try
        {
            return X.XmlConvert.VerifyNCName(value);
        }
        catch (global::System.Exception e) when (e is X.XmlException or ArgumentException)
        {
            throw new XmlException("Invalid " + what + ": " + value, e);
        }
    }

    // Dom keeps a prefixed name given without a namespace as a literal name.
    public static string Literal(string value, string what)
    {
        Require(value, what);
        var colon = value.IndexOf(':');
        if (colon <= 0) return Name(value, what);
        Name(value.Substring(0, colon), what);
        Name(value.Substring(colon + 1), what);
        return value;
    }

    public static string OrNull(string value) => string.IsNullOrEmpty(value) ? null : value;

    public static bool IsDeclaration(X.XmlAttribute a) => a.NamespaceURI == XmlnsUri;

    public static string EscapeText(string s) => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    public static string EscapeAttr(string s) => EscapeText(s).Replace("\"", "&quot;");

    public static string QName(string prefix, string local) => string.IsNullOrEmpty(prefix) ? local : prefix + ":" + local;

    public static void CheckComment(string text)
    {
        Require(text, "Comment");
        if (text.Contains("--") || text.EndsWith("-"))
        {
            throw new XmlException("Invalid XML comment: " + text);
        }
    }
}

public static class Dom
{
    public enum XmlNodeType { COMMENT, ELEMENT, TEXT }

    internal sealed class Tree
    {
        public readonly X.XmlDocument Doc = new() { XmlResolver = null };
        private readonly Seq.Dictionary<X.XmlNode, XmlNode> wrappers = new();
        private int generated;

        public XmlNode Wrap(X.XmlNode node)
        {
            if (node == null || node is X.XmlDocument)
            {
                return null;
            }

            if (!wrappers.TryGetValue(node, out var wrapper))
            {
                wrapper = new XmlNode(this, node);
                wrappers[node] = wrapper;
            }

            return wrapper;
        }

        public string GeneratePrefix(X.XmlNode scope)
        {
            while (true)
            {
                var prefix = "ns" + (++generated);
                if (scope == null || Lookup(scope, prefix) == null)
                {
                    return prefix;
                }
            }
        }

        public readonly Seq.Dictionary<X.XmlNode, string> Literals = new();

        public X.XmlElement Create(X.XmlElement parent, string name, string ns, string prefix)
        {
            if (string.IsNullOrEmpty(ns) && name != null && name.Contains(':'))
            {
                ApexXml.Literal(name, "element name");
                var literal = Doc.CreateElement("", name.Substring(name.IndexOf(':') + 1), "");
                Literals[literal] = name;
                return literal;
            }
            ApexXml.Name(name, "element name");
            ns ??= "";
            if (ns == "")
            {
                prefix = "";
            }
            else if (prefix == null)
            {
                prefix = (parent == null ? null : PrefixFor(parent, ns, true)) ?? GeneratePrefix(parent);
            }
            else if (prefix != "")
            {
                ApexXml.Name(prefix, "prefix");
            }

            var element = Doc.CreateElement(prefix, name, ns);
            var inherited = parent == null ? null : Lookup(parent, prefix);
            if ((inherited ?? "") != ns)
            {
                Declare(element, prefix, ns);
            }

            return element;
        }

        // Copies a parsed subtree, keeping only element, text and comment nodes.
        public void Import(X.XmlNode source, X.XmlNode target, int depth)
        {
            X.XmlText pending = null;
            foreach (X.XmlNode child in source.ChildNodes)
            {
                switch (child.NodeType)
                {
                    case X.XmlNodeType.Text:
                    case X.XmlNodeType.CDATA:
                    case X.XmlNodeType.Whitespace:
                    case X.XmlNodeType.SignificantWhitespace:
                        if (target is X.XmlDocument)
                        {
                            break;
                        }

                        if (pending == null)
                        {
                            pending = Doc.CreateTextNode(child.Value);
                            target.AppendChild(pending);
                        }
                        else
                        {
                            pending.Value += child.Value;
                        }

                        break;
                    case X.XmlNodeType.Comment:
                        Flush(target, ref pending);
                        target.AppendChild(Doc.CreateComment(child.Value));
                        break;
                    case X.XmlNodeType.Element:
                        Flush(target, ref pending);
                        if (depth > ApexXml.MaxDepth)
                        {
                            throw new XmlException("Maximum XML nesting depth of " + ApexXml.MaxDepth + " exceeded");
                        }

                        var element = Doc.CreateElement(child.Prefix, child.LocalName, child.NamespaceURI);
                        foreach (X.XmlAttribute a in child.Attributes)
                        {
                            var copy = Doc.CreateAttribute(a.Prefix, a.LocalName, a.NamespaceURI);
                            copy.Value = a.Value;
                            element.Attributes.Append(copy);
                        }

                        target.AppendChild(element);
                        Import(child, element, depth + 1);
                        break;
                }
            }

            Flush(target, ref pending);
        }

        private static void Flush(X.XmlNode target, ref X.XmlText pending)
        {
            if (pending != null && string.IsNullOrWhiteSpace(pending.Value))
            {
                target.RemoveChild(pending);
            }

            pending = null;
        }
    }

    internal static void Declare(X.XmlElement element, string prefix, string ns)
    {
        var a = prefix == ""
            ? element.OwnerDocument.CreateAttribute("xmlns")
            : element.OwnerDocument.CreateAttribute("xmlns", prefix, ApexXml.XmlnsUri);
        a.Value = ns;
        element.Attributes.SetNamedItem(a);
    }

    private static string DeclaredPrefix(X.XmlAttribute a) => a.Prefix == "xmlns" ? a.LocalName : "";

    internal static string Lookup(X.XmlNode scope, string prefix)
    {
        if (prefix == "xml")
        {
            return ApexXml.XmlUri;
        }

        for (var e = scope as X.XmlElement ?? scope?.ParentNode as X.XmlElement; e != null; e = e.ParentNode as X.XmlElement)
        {
            foreach (X.XmlAttribute a in e.Attributes)
            {
                if (ApexXml.IsDeclaration(a) && DeclaredPrefix(a) == prefix)
                {
                    return a.Value;
                }
            }
        }

        return null;
    }

    internal static string PrefixFor(X.XmlNode scope, string ns, bool allowDefault)
    {
        if (ns == ApexXml.XmlUri)
        {
            return "xml";
        }

        var seen = new HashSet<string>();
        for (var e = scope as X.XmlElement ?? scope?.ParentNode as X.XmlElement; e != null; e = e.ParentNode as X.XmlElement)
        {
            foreach (X.XmlAttribute a in e.Attributes)
            {
                if (!ApexXml.IsDeclaration(a))
                {
                    continue;
                }

                var prefix = DeclaredPrefix(a);
                if (seen.Add(prefix) && a.Value == ns && (allowDefault || prefix != ""))
                {
                    return prefix;
                }
            }
        }

        return null;
    }

    private static void Write(X.XmlNode node, StringBuilder sb, string defaultNs, Seq.Dictionary<X.XmlNode, string> literals)
    {
        switch (node.NodeType)
        {
            case X.XmlNodeType.Text:
                sb.Append(ApexXml.EscapeText(node.Value));
                return;
            case X.XmlNodeType.Comment:
                sb.Append("<!--").Append(node.Value).Append("-->");
                return;
        }

        var e = (X.XmlElement)node;
        var name = literals.TryGetValue(e, out var literal) ? literal : e.Name;
        sb.Append('<').Append(name);
        var attrs = e.Attributes.Cast<X.XmlAttribute>().ToArray();
        foreach (var a in attrs.Where(ApexXml.IsDeclaration))
        {
            sb.Append(' ').Append(a.Name).Append("=\"").Append(ApexXml.EscapeAttr(a.Value)).Append('"');
            if (a.Prefix != "xmlns")
            {
                defaultNs = a.Value;
            }
        }

        if (e.Prefix == "" && e.NamespaceURI != defaultNs)
        {
            defaultNs = e.NamespaceURI;
            sb.Append(" xmlns=\"").Append(ApexXml.EscapeAttr(defaultNs)).Append('"');
        }

        foreach (var a in attrs.Where(a => !ApexXml.IsDeclaration(a)))
        {
            sb.Append(' ').Append(literals.TryGetValue(a, out var key) ? key : a.Name).Append("=\"").Append(ApexXml.EscapeAttr(a.Value)).Append('"');
        }

        if (!e.HasChildNodes)
        {
            sb.Append(" />");
            return;
        }

        sb.Append('>');
        foreach (X.XmlNode child in e.ChildNodes)
        {
            Write(child, sb, defaultNs, literals);
        }

        sb.Append("</").Append(name).Append('>');
    }

    public class Document
    {
        private Tree tree = new();

        public void load(string xml)
        {
            ApexXml.Require(xml, "XML input");
            var parsed = new X.XmlDocument { XmlResolver = null, PreserveWhitespace = true };
            try
            {
                var text = xml.TrimStart('\uFEFF', ' ', '\t', '\r', '\n');
                // Salesforce's parser tolerates a lone '<' at the end of the input.
                if (text.EndsWith('<') && text.Length > 1 && text[..^1].TrimEnd().EndsWith('>')) text = text[..^1];
                using var reader = X.XmlReader.Create(new StringReader(text), ApexXml.Settings());
                parsed.Load(reader);
            }
            catch (X.XmlException e)
            {
                throw new XmlException("Failed to parse XML: " + e.Message, e);
            }

            var loaded = new Tree();
            loaded.Import(parsed, loaded.Doc, 1);
            tree = loaded;
        }

        public XmlNode createRootElement(string name, string @namespace, string prefix)
        {
            if (tree.Doc.DocumentElement != null)
            {
                throw new XmlException("Document already has a root element");
            }

            var root = tree.Create(null, name, @namespace, prefix);
            tree.Doc.AppendChild(root);
            return tree.Wrap(root);
        }

        public XmlNode getRootElement() => tree.Wrap(tree.Doc.DocumentElement);

        public string toXmlString()
        {
            if (tree.Doc.DocumentElement == null)
            {
                return "";
            }

            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
            foreach (X.XmlNode child in tree.Doc.ChildNodes)
            {
                Write(child, sb, "", tree.Literals);
            }

            return sb.ToString();
        }
    }

    public class XmlNode
    {
        private readonly Tree tree;
        private readonly X.XmlNode node;

        internal XmlNode(Tree tree, X.XmlNode node)
        {
            this.tree = tree;
            this.node = node;
        }

        internal X.XmlElement RawElement => Element;
        private X.XmlElement Element => node as X.XmlElement ?? throw new XmlException("Operation requires an ELEMENT node");

        public XmlNodeType getNodeType() => node.NodeType switch
        {
            X.XmlNodeType.Element => XmlNodeType.ELEMENT,
            X.XmlNodeType.Comment => XmlNodeType.COMMENT,
            _ => XmlNodeType.TEXT
        };

        public string getName() => tree.Literals.TryGetValue(node, out var literal) ? literal : (node as X.XmlElement)?.LocalName;

        public string MxName() => getName();

        public string getNamespace() => ApexXml.OrNull((node as X.XmlElement)?.NamespaceURI);

        public XmlNode getParent() => tree.Wrap(node.ParentNode);

        public string getText()
        {
            if (node is not X.XmlElement)
            {
                return node.Value;
            }

            var sb = new StringBuilder();
            foreach (X.XmlNode child in node.ChildNodes)
            {
                if (child is X.XmlText)
                {
                    sb.Append(child.Value);
                }
            }

            return sb.ToString();
        }

        private XmlNode Append(X.XmlNode child) => tree.Wrap(Element.AppendChild(child));

        public XmlNode addChildElement(string name, string @namespace, string prefix) =>
            Append(tree.Create(Element, name, @namespace, prefix));

        public XmlNode addTextNode(string text) => Append(tree.Doc.CreateTextNode(ApexXml.Require(text, "Text")));

        public XmlNode addCommentNode(string text)
        {
            ApexXml.CheckComment(text);
            return Append(tree.Doc.CreateComment(text));
        }

        public List<XmlNode> getChildren() => new(node.ChildNodes.Cast<X.XmlNode>().Select(tree.Wrap));

        public List<XmlNode> getChildElements() => new(node.ChildNodes.OfType<X.XmlElement>().Select(tree.Wrap));

        public XmlNode getChildElement(string name, string @namespace) =>
            tree.Wrap(node.ChildNodes.OfType<X.XmlElement>()
                .FirstOrDefault(c => (tree.Literals.TryGetValue(c, out var literal) ? literal : c.LocalName) == name && c.NamespaceURI == (@namespace ?? "")));

        public bool removeChild(XmlNode childNode)
        {
            if (childNode == null || childNode.node.ParentNode != node)
            {
                return false;
            }

            node.RemoveChild(childNode.node);
            return true;
        }

        public XmlNode insertBefore(XmlNode newChild, XmlNode refChild)
        {
            var parent = Element;
            if (newChild == null)
            {
                throw new XmlException("newChild cannot be null");
            }

            if (refChild != null && refChild.node.ParentNode != node)
            {
                throw new XmlException("refChild is not a child of this node");
            }

            if (newChild == refChild)
            {
                return newChild;
            }

            var child = newChild.tree == tree ? newChild.node : tree.Doc.ImportNode(newChild.node, true);
            try
            {
                return tree.Wrap(parent.InsertBefore(child, refChild?.node));
            }
            catch (global::System.Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                throw new XmlException(e.Message, e);
            }
        }

        public void setNamespace(string prefix, string @namespace)
        {
            prefix ??= "";
            if (prefix != "")
            {
                ApexXml.Name(prefix, "prefix");
                if (string.IsNullOrEmpty(@namespace))
                {
                    throw new XmlException("Namespace is required for prefix " + prefix);
                }
            }

            Declare(Element, prefix, @namespace ?? "");
        }

        public string getNamespaceFor(string prefix) => ApexXml.OrNull(Lookup(node, prefix ?? ""));

        public string getPrefixFor(string @namespace) => PrefixFor(node, ApexXml.Require(@namespace, "Namespace"), true);

        private X.XmlAttribute[] Attributes() => node is X.XmlElement e
            ? e.Attributes.Cast<X.XmlAttribute>().Where(a => !ApexXml.IsDeclaration(a)).ToArray()
            : Array.Empty<X.XmlAttribute>();

        private X.XmlAttribute Find(string key, string ns) =>
            Attributes().FirstOrDefault(a => Key(a) == key && a.NamespaceURI == (ns ?? ""));

        private X.XmlAttribute At(int index)
        {
            var attrs = Attributes();
            if (index < 0 || index >= attrs.Length)
            {
                throw new XmlException("Attribute index out of range: " + index);
            }

            return attrs[index];
        }

        private (string value, string ns) Split(string value)
        {
            var colon = value.IndexOf(':');
            if (colon > 0 && colon < value.Length - 1)
            {
                var ns = Lookup(node, value.Substring(0, colon));
                if (!string.IsNullOrEmpty(ns))
                {
                    return (value.Substring(colon + 1), ns);
                }
            }

            return (value, null);
        }

        public int getAttributeCount() => Attributes().Length;
        private string Key(X.XmlAttribute a) => tree.Literals.TryGetValue(a, out var literal) ? literal : a.LocalName;
        public string getAttributeKeyAt(int index) => Key(At(index));
        public string getAttributeKeyNsAt(int index) => ApexXml.OrNull(At(index).NamespaceURI);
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
            var e = Element;
            var literal = string.IsNullOrEmpty(keyNamespace) && key != null && key.Contains(':');
            if (literal) ApexXml.Literal(key, "attribute name");
            else ApexXml.Name(key, "attribute name");
            ApexXml.Require(value, "Attribute value");
            keyNamespace ??= "";
            if (!string.IsNullOrEmpty(valueNamespace))
            {
                value = BindPrefix(e, valueNamespace) + ":" + value;
            }

            var a = Find(key, keyNamespace);
            if (a == null)
            {
                var prefix = keyNamespace == "" ? "" : BindPrefix(e, keyNamespace);
                a = tree.Doc.CreateAttribute(prefix, literal ? "a" + tree.Literals.Count : key, keyNamespace);
                if (literal) tree.Literals[a] = key;
                e.Attributes.Append(a);
            }

            a.Value = value;
        }

        private string BindPrefix(X.XmlElement e, string ns)
        {
            var prefix = PrefixFor(e, ns, false);
            if (prefix == null)
            {
                prefix = tree.GeneratePrefix(e);
                Declare(e, prefix, ns);
            }

            return prefix;
        }

        public bool removeAttribute(string key, string keyNamespace)
        {
            var a = Find(key, keyNamespace);
            if (a == null)
            {
                return false;
            }

            Element.Attributes.Remove(a);
            return true;
        }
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
    private sealed record Attr(string Prefix, string Local, string Ns, string Value);

    private sealed class Event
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

    private readonly string input;
    private Seq.List<Event> events;
    private int index;
    private string version;
    private bool coalescing;
    private bool namespaceAware = true;

    public XmlStreamReader(string xmlInput)
    {
        input = ApexXml.Require(xmlInput, "XML input");
    }

    private Event Current => (events ??= Parse())[index];

    private Seq.List<Event> Parse()
    {
        var result = new Seq.List<Event> { new() { Tag = XmlTag.START_DOCUMENT, Line = 1, Column = 1 } };
        var open = new Stack<Event>();
        try
        {
            X.XmlReader reader;
            if (namespaceAware)
            {
                reader = X.XmlReader.Create(new StringReader(input.TrimStart('\uFEFF')), ApexXml.Settings());
            }
            else
            {
                reader = new X.XmlTextReader(new StringReader(input.TrimStart('\uFEFF')))
                {
                    Namespaces = false,
                    XmlResolver = null,
                    DtdProcessing = X.DtdProcessing.Parse,
                    EntityHandling = X.EntityHandling.ExpandEntities
                };
            }

            using (reader)
            {
                var info = (X.IXmlLineInfo)reader;
                while (reader.Read())
                {
                    var ev = new Event
                    {
                        Line = info.LineNumber,
                        Column = info.LinePosition,
                        Scope = open.Count > 0 ? open.Peek().Scope : new Seq.Dictionary<string, string>()
                    };
                    switch (reader.NodeType)
                    {
                        case X.XmlNodeType.XmlDeclaration:
                            version = reader.GetAttribute("version");
                            continue;
                        case X.XmlNodeType.Element:
                            if (open.Count >= ApexXml.MaxDepth)
                            {
                                throw new XmlException("Maximum XML nesting depth of " + ApexXml.MaxDepth + " exceeded");
                            }

                            var empty = reader.IsEmptyElement;
                            ev.Tag = XmlTag.START_ELEMENT;
                            ev.Prefix = reader.Prefix;
                            ev.Local = reader.LocalName;
                            ev.Ns = reader.NamespaceURI;
                            ev.Scope = new Seq.Dictionary<string, string>(ev.Scope);
                            while (reader.MoveToNextAttribute())
                            {
                                if (namespaceAware && reader.NamespaceURI == ApexXml.XmlnsUri)
                                {
                                    var p = reader.Prefix == "xmlns" ? reader.LocalName : "";
                                    ev.Declared.Add((p, reader.Value));
                                    ev.Scope[p] = reader.Value;
                                }
                                else
                                {
                                    ev.Attrs.Add(new Attr(reader.Prefix, reader.LocalName, reader.NamespaceURI, reader.Value));
                                }
                            }

                            reader.MoveToElement();
                            result.Add(ev);
                            if (empty)
                            {
                                result.Add(End(ev, ev.Line, ev.Column));
                            }
                            else
                            {
                                open.Push(ev);
                            }

                            continue;
                        case X.XmlNodeType.EndElement:
                            result.Add(End(open.Pop(), ev.Line, ev.Column));
                            continue;
                        case X.XmlNodeType.Text:
                        case X.XmlNodeType.Whitespace:
                        case X.XmlNodeType.SignificantWhitespace:
                            if (open.Count == 0)
                            {
                                continue;
                            }

                            ev.Tag = XmlTag.CHARACTERS;
                            ev.Text = reader.Value;
                            break;
                        case X.XmlNodeType.CDATA:
                            ev.Tag = coalescing ? XmlTag.CHARACTERS : XmlTag.CDATA;
                            ev.Text = reader.Value;
                            break;
                        case X.XmlNodeType.Comment:
                            ev.Tag = XmlTag.COMMENT;
                            ev.Text = reader.Value;
                            break;
                        case X.XmlNodeType.ProcessingInstruction:
                            ev.Tag = XmlTag.PROCESSING_INSTRUCTION;
                            ev.Target = reader.Name;
                            ev.Text = reader.Value;
                            break;
                        case X.XmlNodeType.DocumentType:
                            ev.Tag = XmlTag.DTD;
                            ev.Text = reader.Value;
                            break;
                        default:
                            continue;
                    }

                    var last = result[^1];
                    if (coalescing && ev.Tag == XmlTag.CHARACTERS && last.Tag == XmlTag.CHARACTERS)
                    {
                        last.Text += ev.Text;
                        continue;
                    }

                    result.Add(ev);
                }

                result.Add(new Event { Tag = XmlTag.END_DOCUMENT, Line = info.LineNumber, Column = info.LinePosition });
            }
        }
        catch (X.XmlException e)
        {
            throw new XmlException("Failed to parse XML: " + e.Message, e);
        }

        return result;
    }

    private static Event End(Event start, int line, int column) => new()
    {
        Tag = XmlTag.END_ELEMENT,
        Prefix = start.Prefix,
        Local = start.Local,
        Ns = start.Ns,
        Declared = start.Declared,
        Scope = start.Scope,
        Line = line,
        Column = column
    };

    private void Require(params XmlTag[] tags)
    {
        if (!tags.Contains(Current.Tag))
        {
            throw new XmlException("Method is not valid for event " + Current.Tag);
        }
    }

    private Attr AttrAt(int i)
    {
        Require(XmlTag.START_ELEMENT);
        if (i < 0 || i >= Current.Attrs.Count)
        {
            throw new XmlException("Attribute index out of range: " + i);
        }

        return Current.Attrs[i];
    }

    private (string prefix, string uri) NsAt(int i)
    {
        Require(XmlTag.START_ELEMENT, XmlTag.END_ELEMENT);
        if (i < 0 || i >= Current.Declared.Count)
        {
            throw new XmlException("Namespace index out of range: " + i);
        }

        return Current.Declared[i];
    }

    public int getAttributeCount()
    {
        Require(XmlTag.START_ELEMENT);
        return Current.Attrs.Count;
    }

    public string getAttributeLocalName(int index) => AttrAt(index).Local;
    public string getAttributeNamespace(int index) => ApexXml.OrNull(AttrAt(index).Ns);
    public string getAttributePrefix(int index) => ApexXml.OrNull(AttrAt(index).Prefix);

    public string getAttributeType(int index)
    {
        AttrAt(index);
        return "CDATA";
    }

    public string getAttributeValueAt(int index) => AttrAt(index).Value;

    public string getAttributeValue(string namespaceUri, string localName)
    {
        Require(XmlTag.START_ELEMENT);
        ApexXml.Require(localName, "localName");
        return Current.Attrs.FirstOrDefault(a => a.Local == localName && (namespaceUri == null || a.Ns == namespaceUri))?.Value;
    }

    public XmlTag getEventType() => Current.Tag;

    public string getLocalName()
    {
        return hasName() ? Current.Local : null;
    }

    public string getLocation() => "[row,col]:[" + Current.Line + "," + Current.Column + "]";

    public string getNamespace()
    {
        return hasName() ? ApexXml.OrNull(Current.Ns) : null;
    }

    public string getPrefix()
    {
        return hasName() ? ApexXml.OrNull(Current.Prefix) : null;
    }

    public int getNamespaceCount()
    {
        Require(XmlTag.START_ELEMENT, XmlTag.END_ELEMENT);
        return Current.Declared.Count;
    }

    public string getNamespacePrefix(int index) => ApexXml.OrNull(NsAt(index).prefix);
    public string getNamespaceURIAt(int index) => NsAt(index).uri;

    public string getNamespaceURI(string prefix)
    {
        prefix ??= "";
        if (prefix == "xml")
        {
            return ApexXml.XmlUri;
        }

        return Current.Scope.TryGetValue(prefix, out var uri) ? ApexXml.OrNull(uri) : null;
    }

    public string getPIData()
    {
        Require(XmlTag.PROCESSING_INSTRUCTION);
        return Current.Text;
    }

    public string getPITarget()
    {
        Require(XmlTag.PROCESSING_INSTRUCTION);
        return Current.Target;
    }

    public string getText()
    {
        Require(XmlTag.CHARACTERS, XmlTag.CDATA, XmlTag.COMMENT, XmlTag.DTD, XmlTag.SPACE);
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

    public int next()
    {
        if (!hasNext())
        {
            throw new XmlException("No more XML events");
        }

        index++;
        // StAX XMLStreamConstants event codes.
        return Current.Tag switch
        {
            XmlTag.START_ELEMENT => 1,
            XmlTag.END_ELEMENT => 2,
            XmlTag.PROCESSING_INSTRUCTION => 3,
            XmlTag.CHARACTERS => 4,
            XmlTag.COMMENT => 5,
            XmlTag.SPACE => 6,
            XmlTag.START_DOCUMENT => 7,
            XmlTag.END_DOCUMENT => 8,
            XmlTag.DTD => 11,
            XmlTag.CDATA => 12,
            _ => 0
        };
    }

    public int nextTag()
    {
        while (true)
        {
            var code = next();
            if (hasName())
            {
                return code;
            }

            if (!isWhiteSpace() && Current.Tag is not (XmlTag.COMMENT or XmlTag.PROCESSING_INSTRUCTION))
            {
                throw new XmlException("Expected start or end tag but found " + Current.Tag);
            }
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
        if (index == 0)
        {
            events = null;
        }
    }

    public string toString() => "XmlStreamReader:[length=" + input.Length + ",input=" + input.Substring(0, global::System.Math.Min(50, input.Length)) + "]";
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
    private Seq.Dictionary<string, string> rootScope = new();
    private Frame pending;
    private bool closed;

    private void Check()
    {
        if (closed)
        {
            throw new XmlException("XmlStreamWriter is closed");
        }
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

    private Frame Pending()
    {
        Check();
        return pending ?? throw new XmlException("Attributes and namespaces can only be written on a start tag");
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

    public string getXmlString() => pending == null ? sb.ToString() : sb + (pending.Empty ? "/>" : ">");

    public void writeStartDocument(string encoding, string version)
    {
        Check();
        if (sb.Length > 0)
        {
            throw new XmlException("XML declaration must be at the start of the document");
        }

        sb.Append("<?xml version=\"").Append(version ?? "1.0").Append('"');
        if (!string.IsNullOrEmpty(encoding))
        {
            sb.Append(" encoding=\"").Append(encoding).Append('"');
        }

        sb.Append("?>");
    }

    private void Start(string prefix, string localName, string namespaceUri, bool empty)
    {
        ApexXml.Name(localName, "element name");
        Flush();
        var scope = new Seq.Dictionary<string, string>(Scope());
        if (string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(namespaceUri))
        {
            prefix = scope.FirstOrDefault(kv => kv.Value == namespaceUri).Key;
        }

        if (!string.IsNullOrEmpty(prefix))
        {
            ApexXml.Name(prefix, "prefix");
            if (!string.IsNullOrEmpty(namespaceUri))
            {
                scope[prefix] = namespaceUri;
            }
        }

        var frame = new Frame { Name = ApexXml.QName(prefix, localName), Empty = empty, Scope = scope };
        sb.Append('<').Append(frame.Name);
        pending = frame;
        if (!empty)
        {
            open.Push(frame);
        }
    }

    public void writeStartElement(string prefix, string localName, string namespaceUri) => Start(prefix, localName, namespaceUri, false);
    public void writeEmptyElement(string prefix, string localName, string namespaceUri) => Start(prefix, localName, namespaceUri, true);

    public void writeEndElement()
    {
        Flush();
        if (open.Count == 0)
        {
            throw new XmlException("No open element to end");
        }

        sb.Append("</").Append(open.Pop().Name).Append('>');
    }

    public void writeEndDocument()
    {
        Flush();
        while (open.Count > 0)
        {
            writeEndElement();
        }
    }

    public void setDefaultNamespace(string uri)
    {
        Check();
        Scope()[""] = uri ?? "";
    }

    public void writeDefaultNamespace(string namespaceUri) => writeNamespace("", namespaceUri);
    public void writedefaultNamespace(string namespaceUri) => writeNamespace("", namespaceUri);

    public void writeNamespace(string prefix, string namespaceUri)
    {
        var frame = Pending();
        prefix ??= "";
        namespaceUri ??= "";
        var name = prefix == "" ? "xmlns" : "xmlns:" + ApexXml.Name(prefix, "prefix");
        frame.Scope[prefix] = namespaceUri;
        WriteAttr(name, namespaceUri);
    }

    public void writeAttribute(string prefix, string namespaceUri, string localName, string value)
    {
        var frame = Pending();
        Wide6CCompat.AttributeName(prefix, localName);
        ApexXml.Require(value, "Attribute value");
        if (string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(namespaceUri))
        {
            prefix = frame.Scope.FirstOrDefault(kv => kv.Key != "" && kv.Value == namespaceUri).Key
                ?? throw new XmlException("No prefix bound for namespace " + namespaceUri);
        }

        WriteAttr(ApexXml.QName(prefix, localName), value);
    }

    private void WriteAttr(string name, string value) =>
        sb.Append(' ').Append(name).Append("=\"").Append(ApexXml.EscapeAttr(value)).Append('"');

    public void writeCharacters(string text)
    {
        ApexXml.Require(text, "Text");
        Flush();
        sb.Append(ApexXml.EscapeText(text));
    }

    public void writeCData(string data)
    {
        ApexXml.Require(data, "CDATA");
        Flush();
        sb.Append("<![CDATA[").Append(data.Replace("]]>", "]]]]><![CDATA[>")).Append("]]>");
    }

    public void writeComment(string comment)
    {
        ApexXml.CheckComment(comment);
        Flush();
        sb.Append("<!--").Append(comment).Append("-->");
    }

    public void writeProcessingInstruction(string target, string data)
    {
        ApexXml.Name(target, "processing instruction target");
        if (data != null && data.Contains("?>"))
        {
            throw new XmlException("Invalid processing instruction data");
        }

        Flush();
        sb.Append("<?").Append(target);
        if (!string.IsNullOrEmpty(data))
        {
            sb.Append(' ').Append(data);
        }

        sb.Append("?>");
    }
}
