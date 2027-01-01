@IsTest
private class ProbeSoqlHaving {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<AggregateResult> r = [SELECT Industry FROM Account GROUP BY Industry HAVING COUNT(Id) > 1];
        Assert.areEqual(1, r.size(), 'areEqual(1, r.size())');
        Assert.areEqual('Energy', r[0].get('Industry'), 'areEqual(\'Energy\', r[0].get(\'Industry\'))');
    }
}
