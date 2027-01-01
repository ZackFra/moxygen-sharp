@IsTest
private class ProbeListInsertRemove {
    @IsTest
    static void check() {
        List<Integer> l = new List<Integer>{1, 3};
        l.add(1, 2);
        Assert.areEqual(2, l[1], 'areEqual(2, l[1])');
        Assert.areEqual(1, l.remove(0), 'areEqual(1, l.remove(0))');
        l.set(0, 9);
        Assert.areEqual(9, l[0], 'areEqual(9, l[0])');
    }
}
