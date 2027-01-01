@IsTest
private class ProbeClsTopLevelStatic {
    @IsTest
    static void check() {
        ProbeCounter.bump();
        ProbeCounter.bump();
        Assert.areEqual(2, ProbeCounter.count, 'areEqual(2, ProbeCounter.count)');
    }
}
