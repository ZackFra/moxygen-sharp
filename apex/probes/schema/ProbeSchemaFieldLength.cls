@IsTest
private class ProbeSchemaFieldLength {
    @IsTest
    static void check() {
        Assert.areEqual(255, Account.Name.getDescribe().getLength(), 'areEqual(255, Account.Name.getDescribe().getLength())');
    }
}
