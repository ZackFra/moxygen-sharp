@IsTest
private class ProbeNumLongValueOf {
    @IsTest
    static void check() {
        Long l = Long.valueOf('9999999999');
        Assert.areEqual(9999999999L, l, 'areEqual(9999999999L, l)');
    }
}
