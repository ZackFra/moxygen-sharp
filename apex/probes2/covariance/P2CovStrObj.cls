@IsTest
private class P2CovStrObj {
    @IsTest
    static void check() {
        List<Object> o = new List<String>{'a'};
        Assert.areEqual('a', o[0], '\'a\' ;; o[0]');
    }
}
