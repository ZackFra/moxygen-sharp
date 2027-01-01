@IsTest
private class P2EvDeliver {
    @IsTest
    static void check() {
        EventBus.publish(new Ping__e(Msg__c = 'hello'));
        Test.getEventBus().deliver();
        Assert.areEqual('hello', [SELECT Name FROM Account].Name, '\'hello\' ;; [SELECT Name FROM Account].Name');
    }
}
