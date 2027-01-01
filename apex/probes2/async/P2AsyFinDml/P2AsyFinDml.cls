@IsTest
private class P2AsyFinDml {
    @IsTest
    static void check() {
        Test.startTest();
        System.enqueueJob(new Q());
        Test.stopTest();
        Assert.areEqual(1, [SELECT COUNT() FROM Account], '1 ;; [SELECT COUNT() FROM Account]');
    }
}
