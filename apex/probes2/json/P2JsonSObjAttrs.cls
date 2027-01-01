@IsTest
private class P2JsonSObjAttrs {
    @IsTest
    static void check() {
        Map<String, Object> m = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(new Account(Name = 'a')));
        Assert.areEqual('Account', ((Map<String, Object>) m.get('attributes')).get('type'), '\'Account\' ;; ((Map<String, Object>) m.get(\'attributes\')).get(\'type\')');
    }
}
