@IsTest
private class P2TrgAddError {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { insert new Account(Name = 'x'); } catch (DmlException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected DmlException: insert new Account(Name = \'x\');'); }
        Assert.areEqual(0, [SELECT COUNT() FROM Account], '0 ;; [SELECT COUNT() FROM Account]');
    }
}
