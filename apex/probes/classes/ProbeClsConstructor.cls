@IsTest
private class ProbeClsConstructor {
    @IsTest
    static void check() {
        Point p = new Point(2, 3);
        Assert.areEqual(5, p.sum());
    }

    class Point {
        Integer x; Integer y;
        Point(Integer x, Integer y) { this.x = x; this.y = y; }
        Integer sum() { return x + y; }
    }
}
