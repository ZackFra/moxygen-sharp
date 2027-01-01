@IsTest
private class ProbeDmlCascade {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        insert new Contact(LastName = 'Kid', AccountId = a.Id);
        delete a;
        Assert.areEqual(0, [SELECT COUNT() FROM Contact], 'areEqual(0, [SELECT COUNT() FROM Contact])');
    }
}
