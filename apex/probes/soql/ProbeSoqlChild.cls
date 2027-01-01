@IsTest
private class ProbeSoqlChild {
    @IsTest
    static void check() {
        insert new List<Account>{
            new Account(Name = 'Alpha', Industry = 'Energy', NumberOfEmployees = 10),
            new Account(Name = 'Beta', Industry = 'Energy', NumberOfEmployees = 20),
            new Account(Name = 'Gamma', Industry = 'Banking', NumberOfEmployees = 30)
        };

        Account a = [SELECT Id FROM Account WHERE Name = 'Alpha'];
        insert new List<Contact>{new Contact(LastName = 'One', AccountId = a.Id), new Contact(LastName = 'Two', AccountId = a.Id)};
        Account r = [SELECT Id, (SELECT LastName FROM Contacts ORDER BY LastName) FROM Account WHERE Id = :a.Id];
        Assert.areEqual(2, r.Contacts.size(), 'areEqual(2, r.Contacts.size())');
        Assert.areEqual('One', r.Contacts[0].LastName, 'areEqual(\'One\', r.Contacts[0].LastName)');
    }
}
