@IsTest
private class P2AsyBatchStateful {
    @IsTest
    static void check() {
        Test.startTest();
        Database.executeBatch(new B());
        Test.stopTest();
        Assert.areEqual('start,x,y', String.join(Trk.log(), ','), '\'start,x,y\' ;; String.join(Trk.log(), \',\')');
    }
}
