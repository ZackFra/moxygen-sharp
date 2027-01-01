@IsTest
private class P2AsyCustomIterable {
    @IsTest
    static void check() {
        Test.startTest();
        Database.executeBatch(new B());
        Test.stopTest();
        Assert.areEqual('1,2', String.join(Trk.log(), ','), '\'1,2\' ;; String.join(Trk.log(), \',\')');
    }
}
