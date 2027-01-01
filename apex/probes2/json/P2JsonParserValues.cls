@IsTest
private class P2JsonParserValues {
    @IsTest
    static void check() {
        JSONParser p = JSON.createParser('{"a":7,"b":"x"}');
        p.nextToken(); p.nextToken();
        Assert.areEqual('a', p.getCurrentName(), '\'a\' ;; p.getCurrentName()');
        p.nextValue();
        Assert.areEqual(7, p.getIntegerValue(), '7 ;; p.getIntegerValue()');
        Assert.areEqual(7L, p.getLongValue(), '7L ;; p.getLongValue()');
        p.nextValue();
        Assert.areEqual('x', p.getText(), '\'x\' ;; p.getText()');
    }
}
