@IsTest
private class P2JsonParserSkip {
    @IsTest
    static void check() {
        JSONParser p = JSON.createParser('{"skip":{"x":[1]},"keep":3}');
        p.nextToken(); p.nextToken(); p.nextToken();
        p.skipChildren();
        Assert.areEqual(JSONToken.END_OBJECT, p.getCurrentToken(), 'JSONToken.END_OBJECT ;; p.getCurrentToken()');
        p.nextValue();
        Assert.areEqual(3, p.getIntegerValue(), '3 ;; p.getIntegerValue()');
    }
}
