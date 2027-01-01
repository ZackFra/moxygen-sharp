@IsTest
private class ProbeSynSafeNav {
    @IsTest
    static void check() {
        Account a = null;
        String n = a?.Name;
        Assert.isNull(n, 'isNull(n)');
    }
}
