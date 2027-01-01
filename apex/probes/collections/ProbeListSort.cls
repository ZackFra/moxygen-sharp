@IsTest
private class ProbeListSort {
    @IsTest
    static void check() {
        List<Integer> l = new List<Integer>{3, 1, 2};
        l.sort();
        Assert.areEqual(1, l[0], 'areEqual(1, l[0])');
        Assert.areEqual(3, l[2], 'areEqual(3, l[2])');
    }
}
