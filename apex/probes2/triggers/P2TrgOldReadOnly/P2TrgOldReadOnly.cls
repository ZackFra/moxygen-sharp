@IsTest
private class P2TrgOldReadOnly {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        insert a;
        Boolean thrownFlag = false;
        try {
            update a;
        } catch (DmlException e) {
            thrownFlag = true;
            Assert.isTrue(e.getMessage().contains('System.FinalException: Record is read-only'), e.getMessage());
        }
        Assert.isTrue(thrownFlag, 'expected DmlException');
        Assert.isNull(Trk.text, 'FinalException is not catchable');
    }
}
