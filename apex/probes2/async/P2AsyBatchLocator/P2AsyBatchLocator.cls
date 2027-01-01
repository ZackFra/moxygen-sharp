@IsTest
private class P2AsyBatchLocator {
    @IsTest
    static void check() {
        insert new List<Account>{new Account(Name = 'a'), new Account(Name = 'b')};
        Test.startTest();
        Id j = Database.executeBatch(new B(), 50);
        Test.stopTest();
        Assert.areEqual('2', Trk.log()[0], '\'2\' ;; Trk.log()[0]');
        AsyncApexJob r = [SELECT Status, JobType, TotalJobItems, JobItemsProcessed, NumberOfErrors FROM AsyncApexJob WHERE Id = :j];
        Assert.areEqual('Completed', r.Status, '\'Completed\' ;; r.Status');
        Assert.areEqual('BatchApex', r.JobType, '\'BatchApex\' ;; r.JobType');
        Assert.areEqual(1, r.TotalJobItems, '1 ;; r.TotalJobItems');
        Assert.areEqual(1, r.JobItemsProcessed, '1 ;; r.JobItemsProcessed');
        Assert.areEqual(0, r.NumberOfErrors, '0 ;; r.NumberOfErrors');
    }
}
