@IsTest
private class P2CovNested {
    @IsTest
    static void check() {
        List<List<SObject>> outer = new List<List<SObject>>();
        outer.add(new List<Account>{new Account()});
        Assert.areEqual(1, outer[0].size(), '1 ;; outer[0].size()');
    }
}
