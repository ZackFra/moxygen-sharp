@IsTest
private class ProbeStrSplit {
    @IsTest
    static void check() {
        List<String> parts = 'a,b,c'.split(',');
        Assert.areEqual(3, parts.size(), 'areEqual(3, parts.size())');
        Assert.areEqual('c', parts[2], 'areEqual(\'c\', parts[2])');
        Assert.areEqual(2, 'a.b'.split('\\.').size(), 'areEqual(2, \'a.b\'.split(\'\\\\.\').size())');
    }
}
