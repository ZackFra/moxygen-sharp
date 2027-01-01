@IsTest
private class ProbeNumBitwise {
    @IsTest
    static void check() {
        Assert.areEqual(8, 12 & 10, 'areEqual(8, 12 & 10)');
        Assert.areEqual(14, 12 | 10, 'areEqual(14, 12 | 10)');
        Assert.areEqual(6, 12 ^ 10, 'areEqual(6, 12 ^ 10)');
        Assert.areEqual(8, 1 << 3, 'areEqual(8, 1 << 3)');
        Assert.areEqual(4, 16 >> 2, 'areEqual(4, 16 >> 2)');
    }
}
