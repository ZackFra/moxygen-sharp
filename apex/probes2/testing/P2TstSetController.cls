@IsTest
private class P2TstSetController {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a'), new Account(Name = 'b'), new Account(Name = 'c')};
        ApexPages.StandardSetController sc = new ApexPages.StandardSetController(Database.getQueryLocator([SELECT Id FROM Account]));
        sc.setPageSize(2);
        Assert.areEqual(3, sc.getResultSize(), '3 ;; sc.getResultSize()');
        Assert.areEqual(2, sc.getRecords().size(), '2 ;; sc.getRecords().size()');
        Assert.isTrue(sc.getHasNext(), 'sc.getHasNext()');
        sc.next();
        Assert.areEqual(1, sc.getRecords().size(), '1 ;; sc.getRecords().size()');
    }
}
