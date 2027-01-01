@IsTest
private class ProbeSoqlAggregate {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<AggregateResult> rows = [SELECT SUM(NumberOfEmployees) total, MAX(NumberOfEmployees) hi, MIN(NumberOfEmployees) lo FROM Account];
        AggregateResult ar = rows[0];
        Assert.areEqual(60, ((Decimal) ar.get('total')).intValue(), 'areEqual(60, ((Decimal) ar.get(\'total\')).intValue())');
        Assert.areEqual(30, Integer.valueOf(ar.get('hi')), 'areEqual(30, Integer.valueOf(ar.get(\'hi\')))');
        Assert.areEqual(10, Integer.valueOf(ar.get('lo')), 'areEqual(10, Integer.valueOf(ar.get(\'lo\')))');
    }
}
