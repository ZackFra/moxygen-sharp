@IsTest
private class ProbeStrBlank {
    @IsTest
    static void check() {
        String n = null;
        Assert.isTrue(String.isBlank(n), 'isTrue(String.isBlank(n))');
        Assert.isTrue(String.isBlank('  '), 'isTrue(String.isBlank(\' \'))');
        Assert.isFalse(String.isEmpty('  '), 'isFalse(String.isEmpty(\' \'))');
        Assert.isTrue(String.isNotBlank('x'), 'isTrue(String.isNotBlank(\'x\'))');
    }
}
