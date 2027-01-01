@IsTest
private class P2EvChain {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'a'));
        Test.getEventBus().deliver();
        Test.getEventBus().deliver();
        Assert.areEqual('a', String.join(Trk.log(), ','), '\'a\' ;; String.join(Trk.log(), \',\')');
    }
}
