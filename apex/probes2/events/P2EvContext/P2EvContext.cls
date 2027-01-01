@IsTest
private class P2EvContext {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'a'));
        Test.getEventBus().deliver();
        Assert.areEqual('AFTER_INSERT', Trk.log()[0], '\'AFTER_INSERT\' ;; Trk.log()[0]');
    }
}
