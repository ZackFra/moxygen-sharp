@IsTest
private class P2RefInner {
    @IsTest
    static void check() {
        Type t = Type.forName('P2Thing.Nested');
        Assert.isNotNull(t, 't');
        Assert.areEqual('P2Thing.Nested', t.getName(), '\'P2Thing.Nested\' ;; t.getName()');
    }
}
