@IsTest
private class P2EvPublish {
    @IsTest
    static void check() {
        Database.SaveResult r = EventBus.publish(new Ping__e(Msg__c = 'm'));
        Assert.isTrue(r.isSuccess(), 'r.isSuccess()');
    }
}
