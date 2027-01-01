@IsTest
private class P2TrgCrossObject {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual('AFTER_INSERT,BEFORE_INSERT', String.join(Trk.log, ','), '\'AFTER_INSERT,BEFORE_INSERT\' ;; String.join(Trk.log, \',\')');
    }
}
