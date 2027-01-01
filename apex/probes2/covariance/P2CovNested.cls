@IsTest
private class P2CovNested {
    @IsTest
    static void check() {
        List<List<SObject>> nestedRows = new List<List<SObject>>();
        nestedRows.add(new List<Account>{new Account()});
        Assert.areEqual(1, nestedRows[0].size(), '1 ;; nestedRows[0].size()');
    }
}
