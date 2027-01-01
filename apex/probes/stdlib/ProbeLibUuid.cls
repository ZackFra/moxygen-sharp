@IsTest
private class ProbeLibUuid {
    @IsTest
    static void check() {
        Assert.areEqual(36, UUID.randomUUID().toString().length(), 'areEqual(36, UUID.randomUUID().toString().length())');
    }
}
