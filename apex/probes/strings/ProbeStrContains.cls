@IsTest
private class ProbeStrContains {
    @IsTest
    static void check() {
        Assert.isTrue('Hello'.contains('ell'), 'isTrue(\'Hello\'.contains(\'ell\'))');
        Assert.isFalse('Hello'.contains('ELL'), 'isFalse(\'Hello\'.contains(\'ELL\'))');
        Assert.isTrue('Hello'.containsIgnoreCase('ELL'), 'isTrue(\'Hello\'.containsIgnoreCase(\'ELL\'))');
        Assert.isTrue('Hello'.startsWith('He'), 'isTrue(\'Hello\'.startsWith(\'He\'))');
        Assert.isTrue('Hello'.endsWith('lo'), 'isTrue(\'Hello\'.endsWith(\'lo\'))');
    }
}
