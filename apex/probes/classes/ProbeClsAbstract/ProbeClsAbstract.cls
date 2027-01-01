@IsTest
private class ProbeClsAbstract {
    @IsTest
    static void check() {
        ProbeShape s = new ProbeSquare(3);
        Assert.areEqual(9, s.area(), 'areEqual(9, s.area())');
        Assert.areEqual('area 9', s.describe(), 'areEqual(\'area 9\', s.describe())');
    }
}
