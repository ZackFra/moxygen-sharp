@IsTest
private class ProbeSchemaFieldType {
    @IsTest
    static void check() {
        Assert.areEqual(Schema.DisplayType.STRING, Account.Name.getDescribe().getType(), 'areEqual(Schema.DisplayType.STRING, Account.Name.getDescribe().getType())');
        Assert.areEqual(Schema.DisplayType.REFERENCE, Contact.AccountId.getDescribe().getType(), 'areEqual(Schema.DisplayType.REFERENCE, Contact.AccountId.getDescribe().getType())');
    }
}
