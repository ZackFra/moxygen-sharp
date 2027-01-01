@IsTest
private class ProbeStrContains {
    @IsTest
    static void check() {
        Assert.isTrue('Hello'.contains('ell'));
        Assert.isFalse('Hello'.contains('ELL'));
        Assert.isTrue('Hello'.containsIgnoreCase('ELL'));
        Assert.isTrue('Hello'.startsWith('He'));
        Assert.isTrue('Hello'.endsWith('lo'));
    }
}
