@IsTest
private class P2AsyFutureCallout {
    @IsTest
    static void check() {
        Test.setMock(HttpCalloutMock.class, new F());
        Test.startTest();
        F.go();
        Test.stopTest();
        Assert.areEqual('mocked', Trk.log()[0], '\'mocked\' ;; Trk.log()[0]');
    }
}
