@IsTest
private class ProbeSoqlCountQuery {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Assert.areEqual(3, Database.countQuery('SELECT COUNT() FROM Account'), 'areEqual(3, Database.countQuery(\'SELECT COUNT() FROM Account\'))');
    }
}
