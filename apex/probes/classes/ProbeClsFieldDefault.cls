@IsTest
private class ProbeClsFieldDefault {
    @IsTest
    static void check() {
        Box b = new Box();
        Assert.areEqual(3, b.size);
        Assert.isNull(b.label);
    }

    class Box { Integer size = 3; String label; }
}
