@IsTest
private class P2OopCompIface {
    @IsTest
    static void check() {
        List<I> l = new List<I>{new K(2), new K(1)};
        { Boolean thrownFlag = false; try { l.sort(); } catch (ListException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected ListException: l.sort();'); }
    }

    interface I extends Comparable { Integer v(); }
    class K implements I { Integer n; K(Integer n) { this.n = n; } public Integer v() { return n; } public Integer compareTo(Object o) { return n - ((K) o).n; } }
}
