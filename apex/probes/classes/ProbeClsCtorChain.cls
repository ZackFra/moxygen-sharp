@IsTest
private class ProbeClsCtorChain {
    @IsTest
    static void check() {
        Point p = new Point();
        Assert.areEqual(7, p.x);
    }

    class Point {
        Integer x;
        Point() { this(7); }
        Point(Integer x) { this.x = x; }
    }
}
