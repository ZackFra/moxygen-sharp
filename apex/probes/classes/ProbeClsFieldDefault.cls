@IsTest
private class ProbeClsFieldDefault {
    @IsTest
    static void check() {
        Box b = new Box();
        Assert.areEqual(3, b.size, 'areEqual(3, b.size)');
        Assert.isNull(b.label, 'isNull(b.label)');
    }

    class Box { public Integer size = 3; public String label; }
}
