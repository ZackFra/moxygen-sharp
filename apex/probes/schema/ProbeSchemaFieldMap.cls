@IsTest
private class ProbeSchemaFieldMap {
    @IsTest
    static void check() {
        Map<String, Schema.SObjectField> f = Schema.SObjectType.Account.fields.getMap();
        Assert.isTrue(f.containsKey('name'), 'isTrue(f.containsKey(\'name\'))');
    }
}
