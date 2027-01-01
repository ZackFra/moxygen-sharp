@IsTest
private class P2TrgAddErrorAfter {
    @IsTest
    static void check() {
        insert new Account(Name = 'ok');
        Database.SaveResult r = Database.insert(new Account(Name = 'bad'), false);
        Assert.isFalse(r.isSuccess(), 'r.isSuccess()');
        Assert.areEqual(1, [SELECT COUNT() FROM Contact], '1 ;; [SELECT COUNT() FROM Contact]');
    }
}
