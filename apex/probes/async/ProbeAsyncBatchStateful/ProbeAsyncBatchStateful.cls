@IsTest
private class ProbeAsyncBatchStateful {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a'), new Account(Name = 'b')};
        Test.startTest();
        Database.executeBatch(new ProbeBS());
        Test.stopTest();
        Account t = [SELECT NumberOfEmployees FROM Account WHERE Name = 'total'];
        Assert.areEqual(2, t.NumberOfEmployees, 'areEqual(2, t.NumberOfEmployees)');
    }
}
