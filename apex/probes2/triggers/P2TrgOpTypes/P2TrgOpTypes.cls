@IsTest
private class P2TrgOpTypes {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        update a;
        delete a;
        undelete a;
        Assert.areEqual('BEFORE_UPDATE,AFTER_UPDATE,BEFORE_DELETE,AFTER_DELETE,AFTER_UNDELETE', String.join(Trk.log, ','), '\'BEFORE_UPDATE,AFTER_UPDATE,BEFORE_DELETE,AFTER_DELETE,AFTER_UNDELETE\' ;; String.join(Trk.log, \',\')');
    }
}
