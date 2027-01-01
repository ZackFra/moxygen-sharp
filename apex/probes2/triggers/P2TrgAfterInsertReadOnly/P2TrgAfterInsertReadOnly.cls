@IsTest
private class P2TrgAfterInsertReadOnly {
    @IsTest
    static void check() {
        insert new Account(Name = 'a');
        Assert.areEqual('System.FinalException', Trk.text, '\'System.FinalException\' ;; Trk.text');
    }
}
