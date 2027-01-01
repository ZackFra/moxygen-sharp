@IsTest
private class ProbeAsyncBatchStateful {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a'), new Account(Name = 'b')};
        Test.startTest();
        Database.executeBatch(new ProbeBS());
        Test.stopTest();
        Assert.areEqual(2, [SELECT NumberOfEmployees FROM Account WHERE Name = 'total'].NumberOfEmployees);
    }
}
