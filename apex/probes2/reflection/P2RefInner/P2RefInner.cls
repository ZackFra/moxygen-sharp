@IsTest
private class P2RefInner {
    @IsTest
    static void check() {
        Type t = Type.forName('P2Thing.Inner');
        Assert.isNotNull(t, 't');
        Assert.areEqual('P2Thing.Inner', t.getName(), '\'P2Thing.Inner\' ;; t.getName()');
    }
}
