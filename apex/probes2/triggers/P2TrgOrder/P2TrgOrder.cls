@IsTest
private class P2TrgOrder {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual('BEFORE_INSERT,AFTER_INSERT', String.join(Trk.log, ','), '\'BEFORE_INSERT,AFTER_INSERT\' ;; String.join(Trk.log, \',\')');
    }
}
