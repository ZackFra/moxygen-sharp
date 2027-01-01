@IsTest
private class P2EvPublishList {
    @IsTest
    static void check() {
        List<Database.SaveResult> r = EventBus.publish(new List<Ping__e>{new Ping__e(Msg__c = 'a'), new Ping__e(Msg__c = 'b')});
        Assert.areEqual(2, r.size(), '2 ;; r.size()');
        Assert.isTrue(r[1].isSuccess(), 'r[1].isSuccess()');
    }
}
