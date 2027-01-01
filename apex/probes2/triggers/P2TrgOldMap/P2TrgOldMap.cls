@IsTest
private class P2TrgOldMap {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'before');
        insert a;
        a.Name = 'after';
        update a;
        Assert.areEqual('before>after', Trk.text, '\'before>after\' ;; Trk.text');
    }
}
