@IsTest
private class ProbeStrCharClasses {
    @IsTest
    static void check() {
        Assert.isTrue('abc'.isAlpha(), 'isTrue(\'abc\'.isAlpha())');
        Assert.isTrue('123'.isNumeric(), 'isTrue(\'123\'.isNumeric())');
        Assert.isFalse('12a'.isNumeric(), 'isFalse(\'12a\'.isNumeric())');
        Assert.isTrue('a1'.isAlphanumeric(), 'isTrue(\'a1\'.isAlphanumeric())');
    }
}
