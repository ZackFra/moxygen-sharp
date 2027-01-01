@IsTest
private class ProbeClsCtorChain {
    @IsTest
    static void check() {
        Point p = new Point();
        Assert.areEqual(7, p.x, 'areEqual(7, p.x)');
    }

    class Point {
        public Integer x;
        public Point() { this(7); }
        public Point(Integer x) { this.x = x; }
    }
}
