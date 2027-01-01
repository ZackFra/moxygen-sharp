@IsTest
private class P2CovCustomIter {
    @IsTest
    static void check() {
        Integer t = 0;
        for (Integer i : new R()) t += i;
        Assert.areEqual(6, t, '6 ;; t');
    }

    public class R implements Iterable<Integer> {
        public Iterator<Integer> iterator() { return new It(); }
    }

    public class It implements Iterator<Integer> {
        Integer i = 0;
        public Boolean hasNext() { return i < 3; }
        public Integer next() { i++; return i; }
    }
}
