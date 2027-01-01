@IsTest
private class ProbeClsConstructor {
    @IsTest
    static void check() {
        Point p = new Point(2, 3);
        Assert.areEqual(5, p.sum(), 'areEqual(5, p.sum())');
    }

    class Point {
        public Integer x; public Integer y;
        public Point(Integer x, Integer y) { this.x = x; this.y = y; }
        public Integer sum() { return x + y; }
    }
}
