@IsTest
private class ProbeStrEquality {
    @IsTest
    static void check() {
        Assert.isTrue('abc' == 'ABC', 'isTrue(\'abc\' == \'ABC\')');
        Assert.isFalse('abc'.equals('ABC'), 'isFalse(\'abc\'.equals(\'ABC\'))');
        Assert.isTrue('abc'.equalsIgnoreCase('ABC'), 'isTrue(\'abc\'.equalsIgnoreCase(\'ABC\'))');
    }
}
