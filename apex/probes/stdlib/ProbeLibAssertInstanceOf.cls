@IsTest
private class ProbeLibAssertInstanceOf {
    @IsTest
    static void check() {
        Assert.isInstanceOfType(new Account(), Account.class);
    }
}
