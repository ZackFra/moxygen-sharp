@IsTest
private class ProbeDmlUpdate {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        a.Name = 'B';
        update a;
        Assert.areEqual('B', [SELECT Name FROM Account WHERE Id = :a.Id].Name);
    }
}
