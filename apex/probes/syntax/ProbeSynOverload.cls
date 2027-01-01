@IsTest
private class ProbeSynOverload {
    @IsTest
    static void check() {
        Assert.areEqual('int', kind(1));
        Assert.areEqual('str', kind('x'));
    }

    static String kind(Integer i) { return 'int'; }
    static String kind(String s) { return 'str'; }
}
