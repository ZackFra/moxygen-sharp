@IsTest
private class ProbeLibDom {
    @IsTest
    static void check() {
        Dom.Document doc = new Dom.Document();
        doc.load('<root><item id="7">text</item></root>');
        Dom.XmlNode item = doc.getRootElement().getChildElement('item', null);
        Assert.areEqual('text', item.getText(), 'areEqual(\'text\', item.getText())');
        Assert.areEqual('7', item.getAttribute('id', null), 'areEqual(\'7\', item.getAttribute(\'id\', null))');
    }
}
