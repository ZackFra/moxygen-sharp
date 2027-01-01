@IsTest
private class ProbeSchemaObjectDescribe {
    @IsTest
    static void check() {
        Schema.DescribeSObjectResult d = Account.SObjectType.getDescribe();
        Assert.areEqual('Account', d.getName());
        Assert.areEqual('001', d.getKeyPrefix());
        Assert.isFalse(d.isCustom());
    }
}
