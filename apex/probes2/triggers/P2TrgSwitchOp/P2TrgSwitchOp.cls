@IsTest
private class P2TrgSwitchOp {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        update a;
        Assert.areEqual('ins,upd', String.join(Trk.log, ','), '\'ins,upd\' ;; String.join(Trk.log, \',\')');
    }
}
