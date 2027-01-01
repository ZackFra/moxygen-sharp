@IsTest
private class ProbeDmlUpdateById {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A', Phone = '123');
        insert a;
        update new Account(Id = a.Id, Name = 'B');
        Account r = [SELECT Name, Phone FROM Account WHERE Id = :a.Id];
        Assert.areEqual('B', r.Name, 'areEqual(\'B\', r.Name)');
        Assert.areEqual('123', r.Phone, 'areEqual(\'123\', r.Phone)');
    }
}
