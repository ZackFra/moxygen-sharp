@IsTest
private class P2TrgAddErrorUpdate {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        a.Name = 'y';
        { Boolean thrownFlag = false; try { update a; } catch (DmlException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected DmlException: update a;'); }
        Assert.areEqual('x', [SELECT Name FROM Account].Name, '\'x\' ;; [SELECT Name FROM Account].Name');
    }
}
