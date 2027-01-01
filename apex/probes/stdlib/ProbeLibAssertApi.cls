@IsTest
private class ProbeLibAssertApi {
    @IsTest
    static void check() {
        Assert.areNotEqual(1, 2, 'areNotEqual(1, 2)');
        Assert.isNotNull('x', 'msg');
    }
}
