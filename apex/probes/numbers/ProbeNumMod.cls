@IsTest
private class ProbeNumMod {
    @IsTest
    static void check() {
        Assert.areEqual(1, Math.mod(10, 3), 'areEqual(1, Math.mod(10, 3))');
    }
}
