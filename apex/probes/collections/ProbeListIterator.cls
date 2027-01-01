@IsTest
private class ProbeListIterator {
    @IsTest
    static void check() {
        Iterator<Integer> it = new List<Integer>{1, 2}.iterator();
        Integer sum = 0;
        while (it.hasNext()) { sum += it.next(); }
        Assert.areEqual(3, sum, 'areEqual(3, sum)');
    }
}
