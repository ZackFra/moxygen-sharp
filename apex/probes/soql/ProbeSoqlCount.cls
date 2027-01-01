@IsTest
private class ProbeSoqlCount {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Integer c = [SELECT COUNT() FROM Account];
        Assert.areEqual(3, c, 'areEqual(3, c)');
    }
}
