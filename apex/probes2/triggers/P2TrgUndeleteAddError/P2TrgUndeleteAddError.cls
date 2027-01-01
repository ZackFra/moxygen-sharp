@IsTest
private class P2TrgUndeleteAddError {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        delete a;
        Database.UndeleteResult r = Database.undelete(a, false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual(0, [SELECT COUNT() FROM Account], '0 ;; [SELECT COUNT() FROM Account]');
    }
}
