@IsTest
private class ProbeJsonUntyped {
    @IsTest
    static void check() {
        Map<String, Object> m = (Map<String, Object>) JSON.deserializeUntyped('{"a":[true,"s"],"b":null}');
        List<Object> a = (List<Object>) m.get('a');
        Assert.areEqual(true, a[0]);
        Assert.areEqual('s', a[1]);
        Assert.isTrue(m.containsKey('b'));
        Assert.isNull(m.get('b'));
    }
}
