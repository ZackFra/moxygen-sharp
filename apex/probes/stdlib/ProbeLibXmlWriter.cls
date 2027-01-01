@IsTest
private class ProbeLibXmlWriter {
    @IsTest
    static void check() {
        XmlStreamWriter w = new XmlStreamWriter();
        w.writeStartElement(null, 'a', null);
        w.writeCharacters('b');
        w.writeEndElement();
        Assert.isTrue(w.getXmlString().contains('<a>b</a>'), 'isTrue(w.getXmlString().contains(\'<a>b</a>\'))');
    }
}
