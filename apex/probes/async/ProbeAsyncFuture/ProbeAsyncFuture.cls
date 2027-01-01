@IsTest
private class ProbeAsyncFuture {
    @IsTest
    static void check() {
        Test.startTest();
        ProbeFut.run();
        Assert.areEqual(0, [SELECT COUNT() FROM Account], 'areEqual(0, [SELECT COUNT() FROM Account])');
        Test.stopTest();
        Assert.areEqual(1, [SELECT COUNT() FROM Account], 'areEqual(1, [SELECT COUNT() FROM Account])');
    }
}
