@IsTest
private class P2EvTooLong {
    @IsTest
    static void check() {
        Assert.isFalse(EventBus.publish(new Ping__e(Msg__c = 'x'.repeat(100))).isSuccess(), 'EventBus.publish(new Ping__e(Msg__c = \'x\'.repeat(100))).isSuccess()');
    }
}
