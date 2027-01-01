@IsTest
private class P2StrClasses {
    @IsTest
    static void check() {
        Assert.isTrue('abc def'.isAlphaSpace(), '\'abc def\'.isAlphaSpace()');
        Assert.isFalse('abc def'.isAlpha(), '\'abc def\'.isAlpha()');
        Assert.isTrue('a1'.isAlphanumeric(), '\'a1\'.isAlphanumeric()');
        Assert.isTrue('  '.isWhitespace(), '\'  \'.isWhitespace()');
        Assert.isTrue('abc'.isAsciiPrintable(), '\'abc\'.isAsciiPrintable()');
        Assert.isTrue('abc'.isAllLowerCase(), '\'abc\'.isAllLowerCase()');
        Assert.isTrue('ABC'.isAllUpperCase(), '\'ABC\'.isAllUpperCase()');
        Assert.isTrue('abc'.containsOnly('cba'), '\'abc\'.containsOnly(\'cba\')');
        Assert.isTrue('abc'.containsNone('xyz'), '\'abc\'.containsNone(\'xyz\')');
        Assert.isFalse('abc'.containsWhitespace(), '\'abc\'.containsWhitespace()');
    }
}
