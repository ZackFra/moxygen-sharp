@IsTest
private class P2AsyJobId {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual(String.valueOf(j), Trk.log()[0], 'String.valueOf(j) ;; Trk.log()[0]');
    }
}
