@IsTest
private class ProbeNumBooleanValueOf {
    @IsTest
    static void check() {
        Assert.isTrue(Boolean.valueOf('true'));
        Assert.isFalse(Boolean.valueOf('nope'));
    }
}
