@IsTest
private class ProbeSoqlCountDistinct {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        List<AggregateResult> rows = [SELECT COUNT_DISTINCT(Industry) n FROM Account];
        AggregateResult ar = rows[0];
        Assert.areEqual(2, ar.get('n'), 'areEqual(2, ar.get(\'n\'))');
    }
}
