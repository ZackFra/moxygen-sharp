@IsTest
private class ProbeJsonSerializeMap {
    @IsTest
    static void check() {
        Assert.areEqual('{"a":1}', JSON.serialize(new Map<String, Integer>{'a' => 1}), 'areEqual(\'{"a":1}\', JSON.serialize(new Map<String, Integer>{\'a\' => 1}))');
    }
}
