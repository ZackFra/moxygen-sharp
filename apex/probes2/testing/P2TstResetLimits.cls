@IsTest
private class P2TstResetLimits {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual(1, Limits.getDmlStatements(), '1 ;; Limits.getDmlStatements()');
        Test.startTest();
        Assert.areEqual(0, Limits.getDmlStatements(), '0 ;; Limits.getDmlStatements()');
        Test.stopTest();
        Assert.areEqual(1, Limits.getDmlStatements(), '1 ;; Limits.getDmlStatements()');
    }
}
