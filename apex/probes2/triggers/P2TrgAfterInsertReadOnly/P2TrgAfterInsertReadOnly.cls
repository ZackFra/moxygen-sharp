@IsTest
private class P2TrgAfterInsertReadOnly {
    @IsTest
    static void check() {
        Boolean thrownFlag = false;
        try {
            insert new Account(Name = 'a');
        } catch (DmlException caughtEx) {
            thrownFlag = true;
            Assert.isTrue(caughtEx.getMessage().contains('System.FinalException: Record is read-only'), caughtEx.getMessage());
        }
        Assert.isTrue(thrownFlag, 'expected DmlException');
        Assert.isNull(Trk.text, 'FinalException is not catchable');
    }
}
