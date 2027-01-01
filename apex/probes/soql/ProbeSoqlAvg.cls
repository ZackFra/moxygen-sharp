@IsTest
private class ProbeSoqlAvg {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<AggregateResult> rows = [SELECT AVG(NumberOfEmployees) mean FROM Account];
        AggregateResult ar = rows[0];
        Assert.areEqual(20, ((Decimal) ar.get('mean')).intValue(), 'areEqual(20, ((Decimal) ar.get(\'mean\')).intValue())');
    }
}
