@IsTest
private class P2CovObjBack {
    @IsTest
    static void check() {
        List<Object> o = new List<String>{'a'};
        List<String> s = (List<String>) o;
        Assert.areEqual('a', s[0], '\'a\' ;; s[0]');
    }
}
