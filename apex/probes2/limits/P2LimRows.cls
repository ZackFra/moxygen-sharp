@IsTest
private class P2LimRows {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a'), new Account(Name = 'b')};
        List<Account> l = [SELECT Id FROM Account];
        Assert.areEqual(2, Limits.getQueryRows(), '2 ;; Limits.getQueryRows()');
    }
}
