@IsTest
private class P2JsonGenerator {
    @IsTest
    static void check() {
        JSONGenerator g = JSON.createGenerator(false);
        g.writeStartObject();
        g.writeStringField('s', 'v');
        g.writeFieldName('a');
        g.writeStartArray();
        g.writeNumber(1);
        g.writeBoolean(true);
        g.writeNull();
        g.writeDate(Date.newInstance(2024, 1, 2));
        g.writeEndArray();
        g.writeEndObject();
        Assert.areEqual('{"s":"v","a":[1,true,null,"2024-01-02"]}', g.getAsString(), '\'{"s":"v","a":[1,true,null,"2024-01-02"]}\' ;; g.getAsString()');
    }
}
