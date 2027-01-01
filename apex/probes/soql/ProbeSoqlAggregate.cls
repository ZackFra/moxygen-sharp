@IsTest
private class ProbeSoqlAggregate {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        AggregateResult ar = [SELECT SUM(NumberOfEmployees) total, MAX(NumberOfEmployees) hi, MIN(NumberOfEmployees) lo FROM Account];
        Assert.areEqual(60, ((Decimal) ar.get('total')).intValue());
        Assert.areEqual(30, Integer.valueOf(ar.get('hi')));
        Assert.areEqual(10, Integer.valueOf(ar.get('lo')));
    }
}
