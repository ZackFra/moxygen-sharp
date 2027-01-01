@IsTest
private class P2TrgOldReadOnly {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        insert a;
        Boolean thrownFlag = false;
        try {
            update a;
        } catch (DmlException caughtEx) {
            thrownFlag = true;
            Assert.isTrue(caughtEx.getMessage().contains('System.FinalException: Record is read-only'), caughtEx.getMessage());
        }
        Assert.isTrue(thrownFlag, 'expected DmlException');
        Assert.isNull(Trk.text, 'FinalException is not catchable');
    }
}
