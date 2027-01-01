@IsTest
private class ProbeJsonSObject {
    @IsTest
    static void check() {
        Account a = (Account) JSON.deserialize('{"Name":"Acme"}', Account.class);
        Assert.areEqual('Acme', a.Name, 'areEqual(\'Acme\', a.Name)');
    }
}
