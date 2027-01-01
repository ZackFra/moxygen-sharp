@IsTest
private class P2JsonParserRead {
    @IsTest
    static void check() {
        JSONParser p = JSON.createParser('{"o":{"a":9}}');
        p.nextToken(); p.nextValue();
        Dto o = (Dto) p.readValueAs(Dto.class);
        Assert.areEqual(9, o.a, '9 ;; o.a');
    }

    class Dto { Integer a; }
}
