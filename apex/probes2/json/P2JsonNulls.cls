@IsTest
private class P2JsonNulls {
    @IsTest
    static void check() {
        Assert.areEqual('null', JSON.serialize(null), '\'null\' ;; JSON.serialize(null)');
        Assert.isNull(JSON.deserializeUntyped('null'), 'JSON.deserializeUntyped(\'null\')');
        Assert.isNull(JSON.deserialize('null', String.class), 'JSON.deserialize(\'null\', String.class)');
    }
}
