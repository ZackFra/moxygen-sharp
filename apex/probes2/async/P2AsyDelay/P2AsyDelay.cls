@IsTest
private class P2AsyDelay {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = System.enqueueJob(new Q(), 2);
        Test.stopTest();
        Assert.areEqual('Completed', [SELECT Status FROM AsyncApexJob WHERE Id = :j].Status, '\'Completed\' ;; [SELECT Status FROM AsyncApexJob WHERE Id = :j].Status');
    }
}
