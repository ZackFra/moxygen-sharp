@IsTest
private class ProbeJsonParser {
    @IsTest
    static void check() {
        JSONParser p = JSON.createParser('{"a":1}');
        Assert.areEqual(JSONToken.START_OBJECT, p.nextToken(), 'areEqual(JSONToken.START_OBJECT, p.nextToken())');
        Assert.areEqual(JSONToken.FIELD_NAME, p.nextToken(), 'areEqual(JSONToken.FIELD_NAME, p.nextToken())');
        Assert.areEqual('a', p.getText(), 'areEqual(\'a\', p.getText())');
        p.nextToken();
        Assert.areEqual(1, p.getIntegerValue(), 'areEqual(1, p.getIntegerValue())');
    }
}
