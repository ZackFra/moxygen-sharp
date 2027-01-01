@IsTest
private class ProbeSoqlQueryWithBinds {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<Account> r = Database.queryWithBinds('SELECT Id FROM Account WHERE Name = :n', new Map<String, Object>{'n' => 'Alpha'}, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(1, r.size(), 'areEqual(1, r.size())');
    }
}
