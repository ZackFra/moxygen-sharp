@IsTest
private class ProbeSynShortCircuit {
    @IsTest
    static void check() {
        String s = null;
        Assert.isFalse(s != null && s.length() > 0, 'isFalse(s != null && s.length() > 0)');
        Assert.isTrue(s == null || s.length() > 0, 'isTrue(s == null || s.length() > 0)');
    }
}
