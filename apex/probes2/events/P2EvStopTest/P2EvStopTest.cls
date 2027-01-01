@IsTest
private class P2EvStopTest {
    @IsTest
    static void check() {
        Test.startTest();
        EventBus.publish(new Ping__e(Msg__c = 'hello', N__c = 3));
        Test.stopTest();
        Assert.areEqual(3, [SELECT NumberOfEmployees FROM Account].NumberOfEmployees, '3 ;; [SELECT NumberOfEmployees FROM Account].NumberOfEmployees');
    }
}
