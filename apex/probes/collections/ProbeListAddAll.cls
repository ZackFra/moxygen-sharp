@IsTest
private class ProbeListAddAll {
    @IsTest
    static void check() {
        List<Integer> l = new List<Integer>{1};
        l.addAll(new Set<Integer>{2, 3});
        Assert.areEqual(3, l.size(), 'areEqual(3, l.size())');
    }
}
