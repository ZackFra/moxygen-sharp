@IsTest
private class P2AsyJobId {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual(15, String.valueOf(j).length(), '15 ;; String.valueOf(j).length()');
        Assert.areEqual(18, Trk.log()[0].length(), '18 ;; Trk.log()[0].length()');
        Assert.areEqual(j, Id.valueOf(Trk.log()[0]), 'j ;; Id.valueOf(Trk.log()[0])');
    }
}
