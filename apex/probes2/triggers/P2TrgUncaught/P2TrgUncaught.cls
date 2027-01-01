@IsTest
private class P2TrgUncaught {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { insert new Account(Name = 'x'); } catch (DmlException ex_) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected DmlException: insert new Account(Name = \'x\');'); }
    }
}
