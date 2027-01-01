@IsTest
private class ProbeClsPrivateSet {
    @IsTest
    static void check() {
        Box b = new Box();
        Assert.areEqual(9, b.size, 'areEqual(9, b.size)');
    }

    class Box {
        public Integer size { get; private set; }
        public Box() { size = 9; }
    }
}
