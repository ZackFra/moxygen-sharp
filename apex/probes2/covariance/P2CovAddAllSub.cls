@IsTest
private class P2CovAddAllSub {
    @IsTest
    static void check() {
        List<SObject> s = new List<SObject>();
        s.addAll(new List<Account>{new Account()});
        s.addAll(new List<Contact>{new Contact()});
        Assert.areEqual(2, s.size(), '2 ;; s.size()');
    }
}
