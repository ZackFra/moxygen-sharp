@IsTest
private class P2TrgAfterInsertReadOnly {
    @IsTest
    static void check() {
        Boolean thrownFlag = false;
        try {
            insert new Account(Name = 'a');
        } catch (DmlException e) {
            thrownFlag = true;
            Assert.isTrue(e.getMessage().contains('System.FinalException: Record is read-only'), e.getMessage());
        }
        Assert.isTrue(thrownFlag, 'expected DmlException');
        Assert.isNull(Trk.text, 'FinalException is not catchable');
    }
}
