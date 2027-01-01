@IsTest
private class ProbeNumPrecedence {
    @IsTest
    static void check() {
        Assert.areEqual(14, 2 + 3 * 4, 'areEqual(14, 2 + 3 * 4)');
        Assert.areEqual(20, (2 + 3) * 4, 'areEqual(20, (2 + 3) * 4)');
    }
}
