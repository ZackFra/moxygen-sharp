@IsTest
private class P2JsonSuppressNested {
    @IsTest
    static void check() {
        Dto p = new Dto();
        p.q = new Q();
        Assert.areEqual('{"q":{}}', JSON.serialize(p, true), '\'{"q":{}}\' ;; JSON.serialize(p, true)');
    }

    class Dto { Q q; String s; }
    class Q { String s; }
}
