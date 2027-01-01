@IsTest
private class ProbeJsonSuppressNulls {
    @IsTest
    static void check() {
        Dto d = new Dto();
        d.count = 2;
        Assert.areEqual('{"count":2}', JSON.serialize(d, true), 'areEqual(\'{"count":2}\', JSON.serialize(d, true))');
    }

    class Dto { public String name; public Integer count; }
}
