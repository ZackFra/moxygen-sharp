@IsTest
private class P2TrgAddErrorPartial {
    @IsTest
    static void check() {
        List<Database.SaveResult> r = Database.insert(new List<Account>{new Account(Name = 'ok'), new Account(Name = 'bad')}, false);
        Assert.isTrue(r[0].isSuccess(), 'r[0].isSuccess()');
        Assert.isFalse(r[1].isSuccess(), 'r[1].isSuccess()');
        Assert.areEqual(1, [SELECT COUNT() FROM Account], '1 ;; [SELECT COUNT() FROM Account]');
    }
}
