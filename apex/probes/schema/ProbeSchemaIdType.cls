@IsTest
private class ProbeSchemaIdType {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'A');
        insert a;
        Assert.areEqual(Account.SObjectType, a.Id.getSObjectType(), 'areEqual(Account.SObjectType, a.Id.getSObjectType())');
        Assert.isTrue(String.valueOf(a.Id).startsWith('001'), 'isTrue(String.valueOf(a.Id).startsWith(\'001\'))');
    }
}
