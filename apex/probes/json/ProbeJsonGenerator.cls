@IsTest
private class ProbeJsonGenerator {
    @IsTest
    static void check() {
        JSONGenerator g = JSON.createGenerator(false);
        g.writeStartObject();
        g.writeStringField('k', 'v');
        g.writeEndObject();
        Assert.areEqual('{"k":"v"}', g.getAsString(), 'areEqual(\'{"k":"v"}\', g.getAsString())');
    }
}
