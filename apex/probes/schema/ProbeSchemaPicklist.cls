@IsTest
private class ProbeSchemaPicklist {
    @IsTest
    static void check() {
        Assert.isFalse(Account.Industry.getDescribe().getPicklistValues().isEmpty(), 'isFalse(Account.Industry.getDescribe().getPicklistValues().isEmpty())');
    }
}
