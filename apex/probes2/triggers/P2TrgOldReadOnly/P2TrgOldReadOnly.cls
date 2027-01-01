@IsTest
private class P2TrgOldReadOnly {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        insert a;
        update a;
        Assert.areEqual('System.FinalException', Trk.text, '\'System.FinalException\' ;; Trk.text');
    }
}
