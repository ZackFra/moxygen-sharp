@IsTest
private class ProbeSchemaNewSObject {
    @IsTest
    static void check() {
        SObject o = Account.SObjectType.newSObject();
        o.put('Name', 'X');
        Assert.areEqual('X', o.get('Name'), 'areEqual(\'X\', o.get(\'Name\'))');
    }
}
