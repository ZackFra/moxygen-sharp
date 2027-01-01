@IsTest
private class ProbeSchemaPopulatedFields {
    @IsTest
    static void check() {
        Map<String, Object> m = new Account(Name = 'A').getPopulatedFieldsAsMap();
        Assert.areEqual('A', m.get('Name'), 'areEqual(\'A\', m.get(\'Name\'))');
        Assert.isFalse(m.containsKey('Phone'), 'isFalse(m.containsKey(\'Phone\'))');
    }
}
