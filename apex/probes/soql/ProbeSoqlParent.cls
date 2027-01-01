@IsTest
private class ProbeSoqlParent {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Account a = [SELECT Id FROM Account WHERE Name = 'Alpha'];
        insert new Contact(LastName = 'Kid', AccountId = a.Id);
        Contact c = [SELECT Account.Name FROM Contact WHERE Account.Industry = 'Energy'];
        Assert.areEqual('Alpha', c.Account.Name, 'areEqual(\'Alpha\', c.Account.Name)');
    }
}
