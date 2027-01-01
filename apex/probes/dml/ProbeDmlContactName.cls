@IsTest
private class ProbeDmlContactName {
    @IsTest
    static void check() {
        Contact c = new Contact(FirstName = 'Ada', LastName = 'Lovelace');
        insert c;
        Contact r = [SELECT Name FROM Contact WHERE Id = :c.Id];
        Assert.areEqual('Ada Lovelace', r.Name, 'areEqual(\'Ada Lovelace\', r.Name)');
    }
}
