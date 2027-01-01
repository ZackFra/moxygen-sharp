@IsTest
private class ProbeDmlContactName {
    @IsTest
    static void check() {
        Contact c = new Contact(FirstName = 'Ada', LastName = 'Lovelace');
        insert c;
        Assert.areEqual('Ada Lovelace', [SELECT Name FROM Contact WHERE Id = :c.Id].Name);
    }
}
