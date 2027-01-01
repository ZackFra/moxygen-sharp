@IsTest
private class ProbeNumIntegerValueOf {
    @IsTest
    static void check() {
        Assert.areEqual(123, Integer.valueOf('123'));
        Assert.areEqual(-5, Integer.valueOf('-5'));
    }
}
