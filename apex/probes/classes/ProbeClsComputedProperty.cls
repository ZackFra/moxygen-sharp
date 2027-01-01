@IsTest
private class ProbeClsComputedProperty {
    @IsTest
    static void check() {
        Box b = new Box();
        b.size = 4;
        Assert.areEqual(8, b.twice, 'areEqual(8, b.twice)');
    }

    class Box {
        public Integer size { get; set; }
        public Integer twice { get { return size * 2; } }
    }
}
