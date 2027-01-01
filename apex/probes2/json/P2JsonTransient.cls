@IsTest
private class P2JsonTransient {
    @IsTest
    static void check() {
        Dto p = new Dto();
        p.a = 1; p.b = 2;
        Assert.areEqual('{"a":1}', JSON.serialize(p), '\'{"a":1}\' ;; JSON.serialize(p)');
    }

    class Dto { Integer a; transient Integer b; }
}
