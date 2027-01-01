@IsTest
private class P2CovCustomIter {
    @IsTest
    static void check() {
        Integer t = 0;
        for (Integer i : new R()) t += i;
        Assert.areEqual(6, t, '6 ;; t');
    }

    class R implements Iterable<Integer>, Iterator<Integer> {
        Integer i = 0;
        public Iterator<Integer> iterator() { return this; }
        public Boolean hasNext() { return i < 3; }
        public Integer next() { return ++i; }
    }
}
