@IsTest
private class P2JsonEmpty {
    @IsTest
    static void check() {
        Assert.areEqual('[]', JSON.serialize(new List<String>()), '\'[]\' ;; JSON.serialize(new List<String>())');
        Assert.areEqual('{}', JSON.serialize(new Map<String, Object>()), '\'{}\' ;; JSON.serialize(new Map<String, Object>())');
        Assert.areEqual(0, ((List<Object>) JSON.deserializeUntyped(' [ ] ')).size(), '0 ;; ((List<Object>) JSON.deserializeUntyped(\' [ ] \')).size()');
    }
}
