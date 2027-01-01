@IsTest
private class ProbeStrCompareTo {
    @IsTest
    static void check() {
        Assert.isTrue('a'.compareTo('b') < 0, 'isTrue(\'a\'.compareTo(\'b\') < 0)');
        Assert.areEqual(0, 'a'.compareTo('a'), 'areEqual(0, \'a\'.compareTo(\'a\'))');
    }
}
