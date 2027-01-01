@IsTest
private class ProbeJsonTypedMap {
    @IsTest
    static void check() {
        Map<String, String> m = (Map<String, String>) JSON.deserialize('{"k":"v"}', Map<String, String>.class);
        Assert.areEqual('v', m.get('k'), 'areEqual(\'v\', m.get(\'k\'))');
    }
}
