@IsTest
private class P2RefEquality {
    @IsTest
    static void check() {
        Assert.areEqual(P2Thing.class, Type.forName('P2Thing'), 'P2Thing.class ;; Type.forName(\'P2Thing\')');
        Assert.areEqual('P2Thing', P2Thing.class.getName(), '\'P2Thing\' ;; P2Thing.class.getName()');
    }
}
