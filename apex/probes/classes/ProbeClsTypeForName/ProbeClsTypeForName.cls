@IsTest
private class ProbeClsTypeForName {
    @IsTest
    static void check() {
        Type t = Type.forName('ProbeMade');
        Assert.isNotNull(t, 'isNotNull(t)');
        ProbeMade m = (ProbeMade) t.newInstance();
        Assert.areEqual('made', m.v, 'areEqual(\'made\', m.v)');
    }
}
