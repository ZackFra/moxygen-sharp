@IsTest
private class P2CovParam {
    @IsTest
    static void check() {
        Assert.areEqual(2, count(new List<Account>{new Account(), new Account()}), '2 ;; count(new List<Account>{new Account(), new Account()})');
        Assert.areEqual(1, countO(new List<Integer>{1}), '1 ;; countO(new List<Integer>{1})');
    }

    static Integer count(List<SObject> l) { return l.size(); }
    static Integer countO(List<Object> l) { return l.size(); }
}
