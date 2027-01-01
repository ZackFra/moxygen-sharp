@IsTest
private class P2LimDmlRows {
    @IsTest
    static void check() {
        List<Account> l = new List<Account>{new Account(Name = 'a'), new Account(Name = 'b')};
        insert l;
        update l;
        delete l;
        Assert.areEqual(3, Limits.getDmlStatements(), '3 ;; Limits.getDmlStatements()');
        Assert.areEqual(6, Limits.getDmlRows(), '6 ;; Limits.getDmlRows()');
    }
}
