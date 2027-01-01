@IsTest
private class P2AsyBatchStateless {
    @IsTest
    static void check() {
        Test.startTest();
        Database.executeBatch(new B());
        Test.stopTest();
        Assert.areEqual('init', Trk.log()[0], '\'init\' ;; Trk.log()[0]');
    }
}
