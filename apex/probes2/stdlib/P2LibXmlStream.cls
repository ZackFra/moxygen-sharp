@IsTest
private class P2LibXmlStream {
    @IsTest
    static void check() {
        XmlStreamReader x = new XmlStreamReader('<r a="1"><c>t</c></r>');
        x.nextTag();
        Assert.areEqual('r', x.getLocalName(), '\'r\' ;; x.getLocalName()');
        Assert.areEqual('1', x.getAttributeValue(null, 'a'), '\'1\' ;; x.getAttributeValue(null, \'a\')');
        x.nextTag();
        x.next();
        Assert.areEqual('t', x.getText(), '\'t\' ;; x.getText()');
    }
}
