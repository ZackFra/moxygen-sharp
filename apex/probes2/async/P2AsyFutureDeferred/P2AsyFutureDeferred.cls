@IsTest
private class P2AsyFutureDeferred {
    @IsTest
    static void check() {
        Test.startTest();
        F.go();
        Assert.areEqual(0, Trk.log().size(), '0 ;; Trk.log().size()');
        Assert.areEqual(1, Limits.getFutureCalls(), '1 ;; Limits.getFutureCalls()');
        Test.stopTest();
        Assert.areEqual(1, Trk.log().size(), '1 ;; Trk.log().size()');
    }
}
