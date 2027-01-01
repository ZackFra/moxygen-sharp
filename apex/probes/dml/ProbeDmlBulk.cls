@IsTest
private class ProbeDmlBulk {
    @IsTest
    static void check() {
        List<Account> l = new List<Account>();
        for (Integer i = 0; i < 200; i++) { l.add(new Account(Name = 'A' + i)); }
        insert l;
        Assert.areEqual(200, [SELECT COUNT() FROM Account], 'areEqual(200, [SELECT COUNT() FROM Account])');
        delete l;
        Assert.areEqual(0, [SELECT COUNT() FROM Account], 'areEqual(0, [SELECT COUNT() FROM Account])');
    }
}
