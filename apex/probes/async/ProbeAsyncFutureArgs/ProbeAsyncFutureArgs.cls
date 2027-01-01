@IsTest
private class ProbeAsyncFutureArgs {
    @IsTest
    static void check() {
        Test.startTest();
        ProbeFutArgs.run(new Set<String>{'a', 'b'});
        Test.stopTest();
        Assert.areEqual(2, [SELECT COUNT() FROM Account], 'areEqual(2, [SELECT COUNT() FROM Account])');
    }
}
