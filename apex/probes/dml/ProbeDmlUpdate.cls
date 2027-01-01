@IsTest
private class ProbeDmlUpdate {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        a.Name = 'B';
        update a;
        Account r = [SELECT Name FROM Account WHERE Id = :a.Id];
        Assert.areEqual('B', r.Name, 'areEqual(\'B\', r.Name)');
    }
}
