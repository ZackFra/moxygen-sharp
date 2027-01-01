@IsTest
private class ProbeSoqlGroupBy {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<AggregateResult> r = [SELECT Industry, COUNT(Id) cnt FROM Account GROUP BY Industry ORDER BY Industry];
        Assert.areEqual(2, r.size(), 'areEqual(2, r.size())');
        Assert.areEqual('Banking', r[0].get('Industry'), 'areEqual(\'Banking\', r[0].get(\'Industry\'))');
        Assert.areEqual(2, r[1].get('cnt'), 'areEqual(2, r[1].get(\'cnt\'))');
    }
}
