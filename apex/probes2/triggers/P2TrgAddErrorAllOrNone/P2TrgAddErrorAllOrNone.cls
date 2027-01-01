@IsTest
private class P2TrgAddErrorAllOrNone {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { insert new List<Account>{new Account(Name = 'ok'), new Account(Name = 'bad')}; } catch (DmlException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected DmlException: insert new List<Account>{new Account(Name = \'ok\'), new Account(Name = \'bad\')};'); }
        Assert.areEqual(0, [SELECT COUNT() FROM Account], '0 ;; [SELECT COUNT() FROM Account]');
    }
}
