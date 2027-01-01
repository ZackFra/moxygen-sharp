@IsTest
private class ProbeListAddGet {
    @IsTest
    static void check() {
        List<String> l = new List<String>();
        l.add('a');
        l.add('b');
        Assert.areEqual(2, l.size(), 'areEqual(2, l.size())');
        Assert.areEqual('b', l.get(1), 'areEqual(\'b\', l.get(1))');
        Assert.areEqual('a', l[0], 'areEqual(\'a\', l[0])');
    }
}
