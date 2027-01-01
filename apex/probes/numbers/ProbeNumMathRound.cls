@IsTest
private class ProbeNumMathRound {
    @IsTest
    static void check() {
        Assert.areEqual(3, Math.round(2.6), 'areEqual(3, Math.round(2.6))');
        Assert.areEqual(3.0, Math.ceil(2.1), 'areEqual(3.0, Math.ceil(2.1))');
        Assert.areEqual(2.0, Math.floor(2.9), 'areEqual(2.0, Math.floor(2.9))');
    }
}
