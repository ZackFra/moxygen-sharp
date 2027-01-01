@IsTest
private class P2EvSysFields {
    @IsTest
    static void check() {
        Id publisher = UserInfo.getUserId();
        EventBus.publish(new Ping__e(Msg__c = String.valueOf(publisher)));
        Test.getEventBus().deliver();
        Assert.areEqual('ok', Trk.log()[0], '\'ok\' ;; Trk.log()[0]');
        Assert.areEqual(publisher, UserInfo.getUserId(), 'publisher ;; UserInfo.getUserId()');
    }
}
