@IsTest
private class CoverageWide16MTest {
    static final String DECL = '<?xml version="1.0" encoding="UTF-8"?>';

    static String loadError(String xml) {
        try {
            new Dom.Document().load(xml);
        } catch (Exception e) {
            return e.getMessage();
        }
        return null;
    }

    @IsTest
    static void domParsing() {
        Dom.Document d = new Dom.Document();
        d.load('<!--x--><r xmlns="u" a="&gt;"><![CDATA[c]]>t&amp;v</r>');
        Dom.XmlNode r = d.getRootElement();
        Assert.areEqual(3, r.getChildren().size());
        Assert.areEqual('t&v', r.getText());
        Assert.areEqual(DECL + '<r a=">" xmlns="u">t&amp;v</r>', d.toXmlString());
        Assert.areEqual(DECL, new Dom.Document().toXmlString());
        Assert.areEqual('Encountered premature end of XML: input contained no data', loadError(''));
        Assert.areEqual('Failed to parse XML due to: end tag name </c> must be the same as start tag <r> from line 1 (position: START_TAG seen <r></c>... @1:7) ', loadError('<r></c>'));
        Assert.areEqual('Argument 1 cannot be null', loadError(null));
    }

    @IsTest
    static void domBuilding() {
        Dom.Document d = new Dom.Document();
        Dom.XmlNode r = d.createRootElement('r', null, null);
        Dom.XmlNode a = r.addChildElement('a', 'u', null);
        r.setAttributeNs('k', 'v', 'w', 'x');
        r.insertBefore(a, a);
        Assert.areEqual(DECL + '<r ns1:k="ns2:v" xmlns:ns1="w" xmlns:ns2="x"><ns0:a xmlns:ns0="u" /><ns0:a xmlns:ns0="u" /></r>', d.toXmlString());
        try {
            r.getAttributeKeyAt(3);
            Assert.fail('expected error');
        } catch (XmlException e) {
            Assert.areEqual('Illegal Argument: No attribute found at index 3', e.getMessage());
        }
    }

    @IsTest
    static void streamReader() {
        XmlStreamReader r = new XmlStreamReader('<r>t&amp;u</r>');
        Integer code = r.next();
        Assert.areEqual(1, code);
        Assert.areEqual('Line: 1 Column: 4', r.getLocation());
        Assert.isNull(r.getAttributeValueAt(3));
        String s = '';
        while (r.hasNext()) {
            r.next();
            if (r.hasText()) s += '[' + r.getText() + ']';
        }
        Assert.areEqual('[t][&][u]', s);
        Assert.isNull(r.next());
        try {
            XmlStreamReader bad = new XmlStreamReader('<r></c>');
            while (bad.hasNext()) bad.next();
            Assert.fail('expected error');
        } catch (XmlException e) {
            Assert.areEqual('ParseError at [row,col]:[1,6] Message: The element type "r" must be terminated by the matching end-tag "</r>".', e.getMessage());
        }
    }

    @IsTest
    static void streamWriter() {
        XmlStreamWriter w = new XmlStreamWriter();
        w.writeStartElement(null, 'r', null);
        Assert.areEqual('<r', w.getXmlString());
        w.writeEndElement();
        try {
            w.writeEndElement();
            Assert.fail('expected error');
        } catch (XmlException e) {
            Assert.areEqual('No element was found to write: ', e.getMessage());
        }
    }
}
