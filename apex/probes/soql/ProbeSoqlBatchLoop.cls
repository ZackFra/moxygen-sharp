@IsTest
private class ProbeSoqlBatchLoop {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Integer total = 0;
        for (List<Account> chunk : [SELECT Id FROM Account]) { total += chunk.size(); }
        Assert.areEqual(3, total, 'areEqual(3, total)');
    }
}
