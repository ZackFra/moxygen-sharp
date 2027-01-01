@IsTest
private class P2LibDomNs {
    @IsTest
    static void check() {
        Dom.Document d = new Dom.Document();
        d.load('<r xmlns:p="urn:x"><p:c k="v">t</p:c></r>');
        Dom.XmlNode c = d.getRootElement().getChildElement('c', 'urn:x');
        Assert.areEqual('v', c.getAttributeValue('k', null), '\'v\' ;; c.getAttributeValue(\'k\', null)');
        Assert.areEqual('urn:x', c.getNamespace(), '\'urn:x\' ;; c.getNamespace()');
    }
}
