@IsTest
private class P2JsonPrims {
    @IsTest
    static void check() {
        Assert.areEqual('12', JSON.serialize(12), '\'12\' ;; JSON.serialize(12)');
        Assert.areEqual('true', JSON.serialize(true), '\'true\' ;; JSON.serialize(true)');
        Assert.areEqual('1.5', JSON.serialize(1.5), '\'1.5\' ;; JSON.serialize(1.5)');
        Assert.areEqual(12, (Integer) JSON.deserialize('12', Integer.class), '12 ;; (Integer) JSON.deserialize(\'12\', Integer.class)');
        Assert.isTrue((Boolean) JSON.deserialize('true', Boolean.class), '(Boolean) JSON.deserialize(\'true\', Boolean.class)');
    }
}
