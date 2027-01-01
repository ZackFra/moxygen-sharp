@IsTest
private class P2LimInFuture {
    @IsTest
    static void check() {
        Test.startTest();
        Fut.go();
        Test.stopTest();
        Assert.areEqual(200, [SELECT NumberOfEmployees FROM Account].NumberOfEmployees, '200 ;; [SELECT NumberOfEmployees FROM Account].NumberOfEmployees');
    }
}
