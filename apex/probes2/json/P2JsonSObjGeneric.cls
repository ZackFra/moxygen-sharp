@IsTest
private class P2JsonSObjGeneric {
    @IsTest
    static void check() {
        SObject o = (SObject) JSON.deserialize('{"attributes":{"type":"Account"},"Name":"g"}', SObject.class);
        Assert.isTrue(o instanceof Account, 'o instanceof Account');
        Assert.areEqual('g', o.get('Name'), '\'g\' ;; o.get(\'Name\')');
    }
}
