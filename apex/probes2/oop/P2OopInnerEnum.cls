@IsTest
private class P2OopInnerEnum {
    @IsTest
    static void check() {
        Assert.areEqual(1, E.B.ordinal(), '1 ;; E.B.ordinal()');
        Assert.areEqual(E.A, E.valueOf('A'), 'E.A ;; E.valueOf(\'A\')');
        Assert.areEqual(2, E.values().size(), '2 ;; E.values().size()');
        Assert.areEqual('B', E.B.name(), '\'B\' ;; E.B.name()');
    }

    enum E { A, B }
}
