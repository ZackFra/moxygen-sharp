@IsTest
private class P2OopCloneShallow {
    @IsTest
    static void check() {
        H h = new H();
        H c = h.clone();
        c.l.add('x');
        c.n = 2;
        Assert.areEqual(1, h.l.size(), '1 ;; h.l.size()');
        Assert.areEqual(1, h.n, '1 ;; h.n');
    }

    class H { List<String> l = new List<String>(); Integer n = 1; }
}
