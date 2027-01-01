@IsTest
private class ProbeClsCustomSetter {
    @IsTest
    static void check() {
        Box b = new Box();
        b.size = -5;
        Assert.areEqual(0, b.size, 'areEqual(0, b.size)');
    }

    class Box {
        public Integer size { get; set { size = value < 0 ? 0 : value; } }
    }
}
