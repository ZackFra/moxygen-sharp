@IsTest
private class ProbeSchemaGetType {
    @IsTest
    static void check() {
        SObject o = new Contact();
        Assert.areEqual(Contact.SObjectType, o.getSObjectType(), 'areEqual(Contact.SObjectType, o.getSObjectType())');
    }
}
