@IsTest
private class P2AsyAbort {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = System.enqueueJob(new Q());
        System.abortJob(j);
        Test.stopTest();
        Assert.areEqual(0, Trk.log().size(), '0 ;; Trk.log().size()');
        Assert.areEqual('Aborted', [SELECT Status FROM AsyncApexJob WHERE Id = :j].Status, '\'Aborted\' ;; [SELECT Status FROM AsyncApexJob WHERE Id = :j].Status');
    }
}
