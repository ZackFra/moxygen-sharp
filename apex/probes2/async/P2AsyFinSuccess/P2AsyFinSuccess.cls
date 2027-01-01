@IsTest
private class P2AsyFinSuccess {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = System.enqueueJob(new Q());
        Test.stopTest();
        String r = Trk.log()[0];
        Assert.areEqual('SUCCESS', r.substringBefore(':'), 'SUCCESS ;; r.substringBefore(:)');
        Assert.areEqual(15, String.valueOf(j).length(), '15 ;; String.valueOf(j).length()');
        Assert.areEqual(18, r.substringAfter(':').length(), '18 ;; r.substringAfter(:).length()');
        Assert.areEqual(j, Id.valueOf(r.substringAfter(':')), 'j ;; Id.valueOf(r.substringAfter(:))');
    }
}
