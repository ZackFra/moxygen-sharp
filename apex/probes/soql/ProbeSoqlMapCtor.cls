@IsTest
private class ProbeSoqlMapCtor {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Map<Id, Account> m = new Map<Id, Account>([SELECT Id, Name FROM Account]);
        Assert.areEqual(3, m.size(), 'areEqual(3, m.size())');
    }
}
