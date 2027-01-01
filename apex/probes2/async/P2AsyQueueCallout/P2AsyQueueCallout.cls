@IsTest
private class P2AsyQueueCallout {
    @IsTest
    static void check() {
        Test.setMock(HttpCalloutMock.class, new Q());
        insert new Account(Name = 'a');
        Test.startTest();
        System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual('201', Trk.log()[0], '\'201\' ;; Trk.log()[0]');
    }
}
