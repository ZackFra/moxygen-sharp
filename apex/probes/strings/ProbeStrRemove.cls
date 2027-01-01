@IsTest
private class ProbeStrRemove {
    @IsTest
    static void check() {
        Assert.areEqual('ac', 'abc'.remove('b'), 'areEqual(\'ac\', \'abc\'.remove(\'b\'))');
        Assert.areEqual('bc', 'abc'.removeStart('a'), 'areEqual(\'bc\', \'abc\'.removeStart(\'a\'))');
        Assert.areEqual('ab', 'abc'.removeEnd('c'), 'areEqual(\'ab\', \'abc\'.removeEnd(\'c\'))');
    }
}
