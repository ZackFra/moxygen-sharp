@IsTest
private class P2StrCompare {
    @IsTest
    static void check() {
        Assert.areEqual(0, 'ABC'.compareTo('ABC'), '0 ;; \'ABC\'.compareTo(\'ABC\')');
        Assert.isTrue('a'.compareTo('b') < 0, '\'a\'.compareTo(\'b\') < 0');
        Assert.isFalse('a'.equals('A'), '\'a\'.equals(\'A\')');
        Assert.isTrue('a' == 'A', '\'a\' == \'A\'');
        Assert.isTrue('a'.equalsIgnoreCase('A'), '\'a\'.equalsIgnoreCase(\'A\')');
    }
}
