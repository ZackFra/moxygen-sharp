@IsTest
private class ProbeStrValueOf {
    @IsTest
    static void check() {
        Assert.areEqual('42', String.valueOf(42), 'areEqual(\'42\', String.valueOf(42))');
        Assert.areEqual('true', String.valueOf(true), 'areEqual(\'true\', String.valueOf(true))');
    }
}
