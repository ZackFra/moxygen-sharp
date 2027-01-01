@IsTest
private class ProbeStrRemove {
    @IsTest
    static void check() {
        Assert.areEqual('ac', 'abc'.remove('b'));
        Assert.areEqual('bc', 'abc'.removeStart('a'));
        Assert.areEqual('ab', 'abc'.removeEnd('c'));
    }
}
