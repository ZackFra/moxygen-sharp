@IsTest
private class P2EvRetry {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'a'));
        Test.getEventBus().deliver();
        Test.getEventBus().deliver();
        Assert.areEqual('0,1', String.join(Trk.log(), ','), '\'0,1\' ;; String.join(Trk.log(), \',\')');
    }
}
