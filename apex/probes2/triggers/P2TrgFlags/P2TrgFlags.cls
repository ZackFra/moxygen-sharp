@IsTest
private class P2TrgFlags {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        update a;
        delete a;
        undelete a;
        Assert.areEqual('BI,AU,AD,AR', String.join(Trk.log, ','), '\'BI,AU,AD,AR\' ;; String.join(Trk.log, \',\')');
    }
}
