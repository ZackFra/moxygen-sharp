@IsTest
private class ProbeClsSuperCall {
    @IsTest
    static void check() {
        Assert.areEqual('base+sub', new ProbeSub().name(), 'areEqual(\'base+sub\', new ProbeSub().name())');
    }
}
