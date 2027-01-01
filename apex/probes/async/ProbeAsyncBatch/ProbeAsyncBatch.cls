@IsTest
private class ProbeAsyncBatch {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a'), new Account(Name = 'b')};
        Test.startTest();
        Database.executeBatch(new ProbeB(), 200);
        Test.stopTest();
        Assert.areEqual(2, [SELECT COUNT() FROM Account WHERE Phone = 'done'], 'areEqual(2, [SELECT COUNT() FROM Account WHERE Phone = \'done\'])');
    }
}
