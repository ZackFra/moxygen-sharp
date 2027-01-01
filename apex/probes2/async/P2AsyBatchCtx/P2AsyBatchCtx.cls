@IsTest
private class P2AsyBatchCtx {
    @IsTest
    static void check() {
        Test.startTest();
        Id j = Database.executeBatch(new B());
        Test.stopTest();
        Assert.areEqual(String.valueOf(j), Trk.log()[0], 'String.valueOf(j) ;; Trk.log()[0]');
    }
}
