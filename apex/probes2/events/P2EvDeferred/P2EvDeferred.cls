@IsTest
private class P2EvDeferred {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'hello'));
        Assert.areEqual(0, Trk.log().size(), '0 ;; Trk.log().size()');
        Test.getEventBus().deliver();
        Assert.areEqual(1, Trk.log().size(), '1 ;; Trk.log().size()');
    }
}
