@IsTest
private class ProbeListClone {
    @IsTest
    static void check() {
        List<Integer> l = new List<Integer>{1};
        List<Integer> c = l.clone();
        c.add(2);
        Assert.areEqual(1, l.size(), 'areEqual(1, l.size())');
        c.clear();
        Assert.isTrue(c.isEmpty(), 'isTrue(c.isEmpty())');
    }
}
