@IsTest
private class ProbeListSortStrings {
    @IsTest
    static void check() {
        List<String> l = new List<String>{'pear', 'apple', 'fig'};
        l.sort();
        Assert.areEqual('apple', l[0], 'areEqual(\'apple\', l[0])');
    }
}
