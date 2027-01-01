@IsTest
private class P2JsonGenObject {
    @IsTest
    static void check() {
        JSONGenerator g = JSON.createGenerator(false);
        g.writeStartObject();
        g.writeObjectField('o', new List<Integer>{1, 2});
        g.writeNullField('n');
        g.writeEndObject();
        g.close();
        Assert.isTrue(g.isClosed(), 'g.isClosed()');
        Assert.areEqual('{"o":[1,2],"n":null}', g.getAsString(), '\'{"o":[1,2],"n":null}\' ;; g.getAsString()');
    }
}
