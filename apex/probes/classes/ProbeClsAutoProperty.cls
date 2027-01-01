@IsTest
private class ProbeClsAutoProperty {
    @IsTest
    static void check() {
        Box b = new Box();
        b.size = 4;
        Assert.areEqual(4, b.size, 'areEqual(4, b.size)');
    }

    class Box { public Integer size { get; set; } }
}
