@IsTest
private class P2TrgAddErrorDelete {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        { Boolean thrownFlag = false; try { delete a; } catch (DmlException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected DmlException: delete a;'); }
        Assert.areEqual(1, [SELECT COUNT() FROM Account], '1 ;; [SELECT COUNT() FROM Account]');
    }
}
