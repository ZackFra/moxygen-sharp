@IsTest
private class ProbeStrEquality {
    @IsTest
    static void check() {
        Assert.isTrue('abc' == 'ABC');
        Assert.isFalse('abc'.equals('ABC'));
        Assert.isTrue('abc'.equalsIgnoreCase('ABC'));
    }
}
