@IsTest
private class P2TstCreatedDate {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        Datetime d = Datetime.newInstanceGmt(2015, 6, 1, 0, 0, 0);
        Test.setCreatedDate(a.Id, d);
        Assert.areEqual(d, [SELECT CreatedDate FROM Account].CreatedDate, 'd ;; [SELECT CreatedDate FROM Account].CreatedDate');
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE CreatedDate = TODAY], '0 ;; [SELECT COUNT() FROM Account WHERE CreatedDate = TODAY]');
    }
}
