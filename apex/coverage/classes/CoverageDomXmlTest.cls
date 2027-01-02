@IsTest
private class CoverageDomXmlTest {
    static final String DECL = '<?xml version="1.0" encoding="UTF-8"?>';

    static Dom.Document parse(String xml) {
        Dom.Document doc = new Dom.Document();
        doc.load(xml);
        return doc;
    }

    @IsTest
    static void loadsAndWalksDocument() {
        Dom.Document empty = new Dom.Document();
        Assert.isNull(empty.getRootElement(), 'no root before load');

        Dom.Document doc = parse('<name>\n    <firstName>Suvain</firstName>\n    <lastName>Singh</lastName>\n</name>');
        Dom.XmlNode root = doc.getRootElement();
        Assert.areEqual('name', root.getName(), 'root name');
        Assert.isNull(root.getNamespace(), 'no namespace');
        Assert.isNull(root.getParent(), 'root has no parent');
        Assert.areEqual(Dom.XmlNodeType.ELEMENT, root.getNodeType(), 'element type');
        Assert.areEqual(5, root.getChildren().size(), 'indentation is kept');

        Dom.XmlNode first = root.getChildElement('firstName', null);
        Assert.areEqual('Suvain', first.getText(), 'element text');
        Assert.areEqual('name', first.getParent().getName(), 'parent');
        Dom.XmlNode text = first.getChildren()[0];
        Assert.areEqual(Dom.XmlNodeType.TEXT, text.getNodeType(), 'text type');
        Assert.areEqual('Suvain', text.getText(), 'text node value');
        Assert.isNull(root.getChildElement('missing', null), 'missing child');

        String joined = '';
        for (Dom.XmlNode child : root.getChildElements()) {
            joined += child.getText();
        }
        Assert.areEqual('SuvainSingh', joined, 'child order');
    }

    @IsTest
    static void rejectsMalformedXml() {
        for (String bad : new List<String>{ '<a><b></a>', 'not xml', '', '<a/><b/>' }) {
            Boolean thrown = false;
            try {
                parse(bad);
            } catch (XmlException e) {
                thrown = true;
            }
            Assert.isTrue(thrown, 'XmlException for ' + bad);
        }
    }

    @IsTest
    static void buildsAndSerializes() {
        Dom.Document doc = new Dom.Document();
        Dom.XmlNode root = doc.createRootElement('root', null, null);
        Boolean thrown = false;
        try {
            doc.createRootElement('again', null, null);
        } catch (XmlException e) {
            thrown = true;
        }
        Assert.isTrue(thrown, 'second root rejected');

        Dom.XmlNode note = root.addCommentNode('hi');
        Assert.areEqual(Dom.XmlNodeType.COMMENT, note.getNodeType(), 'comment type');
        Assert.areEqual('hi', note.getText(), 'comment text');
        Dom.XmlNode a = root.addChildElement('a', null, null);
        a.addTextNode('1 < 2');
        Dom.XmlNode b = root.addChildElement('b', null, null);
        Assert.areEqual(3, root.getChildren().size(), 'all children');
        Assert.areEqual(2, root.getChildElements().size(), 'element children');
        Assert.areEqual(DECL + '<root><!--hi--><a>1 &lt; 2</a><b /></root>', doc.toXmlString(), 'serialized');

        root.insertBefore(b, a);
        Assert.areEqual('b', root.getChildElements()[0].getName(), 'inserted child');
        Assert.isTrue(root.removeChild(b), 'removed');
        Assert.isTrue(root.removeChild(b), 'second copy removed');
        Assert.isTrue(root.removeChild(b), 'already removed');
        Assert.areEqual('root', b.getParent().getName(), 'parent is remembered');
    }

    @IsTest
    static void handlesNamespaces() {
        String soap = 'http://schemas.xmlsoap.org/soap/envelope/';
        String xsi = 'http://www.w3.org/2001/XMLSchema-instance';
        String svc = 'http://www.myservice.com/services/MyService/';
        Dom.Document doc = new Dom.Document();
        Dom.XmlNode env = doc.createRootElement('Envelope', soap, 'soapenv');
        env.setNamespace('xsi', xsi);
        env.setAttributeNS('schemaLocation', soap, xsi, null);
        Dom.XmlNode body = env.addChildElement('Body', soap, null);
        body.addChildElement('echo', svc, 'req').addChildElement('category', svc, null).addTextNode('classifieds');

        Dom.XmlNode copy = parse(doc.toXmlString()).getRootElement();
        Assert.areEqual(soap, copy.getNamespace(), 'root namespace');
        Assert.areEqual(xsi, copy.getNamespaceFor('xsi'), 'namespace for prefix');
        Assert.areEqual('soapenv', copy.getPrefixFor(soap), 'prefix for namespace');
        Assert.areEqual(soap, copy.getAttribute('schemaLocation', xsi), 'namespaced attribute');
        Assert.isNull(copy.getChildElement('Body', null), 'namespace required');
        Dom.XmlNode echo = copy.getChildElement('Body', soap).getChildElement('echo', svc);
        Assert.areEqual('req', echo.getPrefixFor(svc), 'reused prefix');
        Assert.areEqual('classifieds', echo.getChildElement('category', svc).getText(), 'nested text');

        Dom.XmlNode auto = body.addChildElement('auto', 'urn:auto', null);
        Assert.isTrue(auto.getPrefixFor('urn:auto').startsWith('ns'), 'generated prefix');
        Dom.XmlNode def = body.addChildElement('def', 'urn:def', '');
        Assert.areEqual('urn:def', def.getNamespaceFor(''), 'default namespace');
        Assert.areEqual('urn:def', parse(doc.toXmlString()).getRootElement()
            .getChildElement('Body', soap).getChildElement('def', 'urn:def').getNamespace(), 'default round trip');
    }

    @IsTest
    static void handlesAttributes() {
        Dom.XmlNode sq = parse('<square dimension="2" ns1:example="ns2:test" xmlns:ns1="http://ns1" xmlns:ns2="http://ns2"/>').getRootElement();
        Assert.areEqual(2, sq.getAttributeCount(), 'declarations excluded');
        Assert.areEqual('dimension', sq.getAttributeKeyAt(0), 'key 0');
        Assert.isNull(sq.getAttributeKeyNsAt(0), 'no key ns');
        Assert.areEqual('example', sq.getAttributeKeyAt(1), 'key 1');
        Assert.areEqual('http://ns1', sq.getAttributeKeyNsAt(1), 'key ns');
        Assert.areEqual('ns2:test', sq.getAttribute('example', 'http://ns1'), 'qualified value');
        Assert.areEqual('test', sq.getAttributeValue('example', 'http://ns1'), 'local value');
        Assert.areEqual('http://ns2', sq.getAttributeValueNs('example', 'http://ns1'), 'value ns');
        Assert.isNull(sq.getAttribute('nope', null), 'missing attribute');

        sq.setAttribute('dimension', '3');
        Assert.areEqual('3', sq.getAttributeValue('dimension', null), 'updated');
        sq.setAttributeNs('k', 'v', 'http://ns1', 'http://ns2');
        Assert.areEqual('ns2:v', sq.getAttribute('k', 'http://ns1'), 'set qualified');
        Assert.isTrue(sq.removeAttribute('k', 'http://ns1'), 'removed attribute');
        Assert.isFalse(sq.removeAttribute('k', 'http://ns1'), 'attribute gone');
        Assert.areEqual(2, sq.getAttributeCount(), 'count restored');
    }

    @IsTest
    static void readsStream() {
        XmlStreamReader r = new XmlStreamReader('<?xml version="1.0"?><books xmlns:p="urn:p" p:id="7">\n<!--c--><?pi d?><book>My <![CDATA[Book]]></book><end/></books>');
        Assert.areEqual(XmlTag.START_DOCUMENT, r.getEventType(), 'starts at document');
        Assert.areEqual('1.0', r.getVersion(), 'version');
        Assert.areEqual(1, r.nextTag(), 'start code');
        Assert.isTrue(r.isStartElement() && r.hasName(), 'start element');
        Assert.areEqual('books', r.getLocalName(), 'local name');
        Assert.areEqual(1, r.getAttributeCount(), 'attribute count');
        Assert.areEqual('id', r.getAttributeLocalName(0), 'attr name');
        Assert.areEqual('p', r.getAttributePrefix(0), 'attr prefix');
        Assert.areEqual('urn:p', r.getAttributeNamespace(0), 'attr ns');
        Assert.areEqual('7', r.getAttributeValueAt(0), 'attr at');
        Assert.areEqual('7', r.getAttributeValue('urn:p', 'id'), 'attr by name');
        Assert.areEqual('CDATA', r.getAttributeType(0), 'attr type');
        Assert.areEqual(1, r.getNamespaceCount(), 'ns count');
        Assert.areEqual('p', r.getNamespacePrefix(0), 'ns prefix');
        Assert.areEqual('urn:p', r.getNamespaceURIAt(0), 'ns uri at');
        Assert.areEqual('urn:p', r.getNamespaceURI('p'), 'ns uri');
        Assert.areEqual('', r.getPrefix(), 'no prefix');
        Assert.isNotNull(r.getLocation(), 'location');
        r.next();
        Assert.isTrue(r.isCharacters() && r.isWhiteSpace() && r.hasText(), 'whitespace');
        r.next();
        Assert.areEqual(XmlTag.COMMENT, r.getEventType(), 'comment');
        r.next();
        Assert.areEqual('pi', r.getPITarget(), 'pi target');
        Assert.areEqual('d', r.getPIData(), 'pi data');
        r.nextTag();
        r.next();
        Assert.areEqual('My ', r.getText(), 'characters');
        r.next();
        Assert.areEqual(XmlTag.CHARACTERS, r.getEventType(), 'cdata');
        Assert.areEqual(2, r.next(), 'end code');
        Assert.isTrue(r.isEndElement(), 'end element');
        Integer ends = 0;
        while (r.hasNext()) {
            r.next();
            if (r.isEndElement()) {
                ends++;
            }
        }
        Assert.areEqual(2, ends, 'empty element has end');
        Assert.areEqual(XmlTag.END_DOCUMENT, r.getEventType(), 'end document');

        XmlStreamReader c = new XmlStreamReader('<p:a xmlns:p="urn:p">x<![CDATA[y]]></p:a>');
        c.setCoalescing(true);
        c.next();
        Assert.areEqual('urn:p', c.getNamespace(), 'element ns');
        c.next();
        Assert.areEqual('xy', c.getText(), 'coalesced');

        XmlStreamReader n = new XmlStreamReader('<p:a/>');
        n.setNamespaceAware(false);
        n.next();
        Assert.areEqual('p:a', n.getLocalName(), 'namespace unaware');
    }

    @IsTest
    static void writesStream() {
        XmlStreamWriter w = new XmlStreamWriter();
        w.writeStartDocument(null, '1.0');
        w.writeProcessingInstruction('target', 'data');
        w.writeStartElement('m', 'Library', 'http://www.book.com');
        w.writeNamespace('m', 'http://www.book.com');
        w.writeComment('Book starts here');
        w.setDefaultNamespace('http://www.defns.com');
        w.writeCData('<Cdata> I like CData </Cdata>');
        w.writeStartElement(null, 'book', null);
        w.writeDefaultNamespace('http://www.defns.com');
        w.writeAttribute(null, null, 'author', 'Manoj');
        w.writeCharacters('This is my book');
        w.writeEndElement();
        w.writeEmptyElement(null, 'ISBN', null);
        w.writeEndElement();
        w.writeEndDocument();
        String expected = '<?xml version="1.0"?><?target data?>' +
            '<m:Library xmlns:m="http://www.book.com">' +
            '<!--Book starts here-->' +
            '<![CDATA[<Cdata> I like CData </Cdata>]]>' +
            '<book xmlns="http://www.defns.com" author="Manoj">This is my book</book><ISBN/></m:Library>';
        Assert.areEqual(expected, w.getXmlString(), 'documented output');
        w.close();

        HttpRequest req = new HttpRequest();
        req.setBodyDocument(parse(expected));
        Assert.areEqual('Library', req.getBodyDocument().getRootElement().getName(), 'request body');
        HttpResponse res = new HttpResponse();
        res.setBody(expected);
        Assert.areEqual('Library', res.getBodyDocument().getRootElement().getName(), 'response body');
        Assert.isTrue(res.getXmlStreamReader().hasNext(), 'response reader');
    }
}
