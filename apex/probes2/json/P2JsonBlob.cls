@IsTest
private class P2JsonBlob {
    @IsTest
    static void check() {
        Assert.areEqual('"YWJj"', JSON.serialize(Blob.valueOf('abc')), '\'"YWJj"\' ;; JSON.serialize(Blob.valueOf(\'abc\'))');
        Assert.areEqual('abc', ((Blob) JSON.deserialize('"YWJj"', Blob.class)).toString(), '\'abc\' ;; ((Blob) JSON.deserialize(\'"YWJj"\', Blob.class)).toString()');
    }
}
