@IsTest
private class ProbeSchemaReferenceTo {
    @IsTest
    static void check() {
        Assert.areEqual(Account.SObjectType, Contact.AccountId.getDescribe().getReferenceTo()[0], 'areEqual(Account.SObjectType, Contact.AccountId.getDescribe().getReferenceTo()[0])');
    }
}
