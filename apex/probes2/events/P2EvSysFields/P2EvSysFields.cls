@IsTest
private class P2EvSysFields {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'a'));
        Test.getEventBus().deliver();
        Assert.areEqual('ok', Trk.log()[0], '\'ok\' ;; Trk.log()[0]');
    }
}
