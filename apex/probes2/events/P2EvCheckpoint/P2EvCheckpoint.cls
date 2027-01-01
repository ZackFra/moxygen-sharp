@IsTest
private class P2EvCheckpoint {
    @IsTest
    static void check() {
        EventBus.publish(new List<Ping__e>{new Ping__e(Msg__c = 'a'), new Ping__e(Msg__c = 'b')});
        Test.getEventBus().deliver();
        Test.getEventBus().deliver();
        Assert.areEqual('a,b', String.join(Trk.log(), ','), '\'a,b\' ;; String.join(Trk.log(), \',\')');
    }
}
