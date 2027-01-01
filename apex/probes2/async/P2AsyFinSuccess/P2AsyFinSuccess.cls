@IsTest
private class P2AsyFinSuccess {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual('SUCCESS:' + j, Trk.log()[0], '\'SUCCESS:\' + j ;; Trk.log()[0]');
    }
}
