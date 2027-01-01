@IsTest
private class P2RefFactory {
    @IsTest
    static void check() {
        P2I i = (P2I) Type.forName('P2Thing').newInstance();
        Assert.areEqual('hi', i.f(), '\'hi\' ;; i.f()');
    }
}
