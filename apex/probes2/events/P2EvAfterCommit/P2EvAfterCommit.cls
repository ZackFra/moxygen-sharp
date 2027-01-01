@IsTest
private class P2EvAfterCommit {
    @IsTest
    static void check() {
        Test.startTest();
        EventBus.publish(new Pong__e(Msg__c = 'c'));
        Test.stopTest();
        Assert.areEqual('c', String.join(Trk.log(), ','), '\'c\' ;; String.join(Trk.log(), \',\')');
    }
}
