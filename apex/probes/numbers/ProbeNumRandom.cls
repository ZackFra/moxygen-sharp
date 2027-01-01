@IsTest
private class ProbeNumRandom {
    @IsTest
    static void check() {
        Double r = Math.random();
        Assert.isTrue(r >= 0 && r < 1, 'isTrue(r >= 0 && r < 1)');
    }
}
