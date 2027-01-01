@IsTest
private class P2AsyFinNoEx {
    @IsTest
    static void check() {
        Test.startTest();
        System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual('none', Trk.log()[0], '\'none\' ;; Trk.log()[0]');
    }
}
