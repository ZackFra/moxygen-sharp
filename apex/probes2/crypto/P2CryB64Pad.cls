@IsTest
private class P2CryB64Pad {
    @IsTest
    static void check() {
        Assert.areEqual('YQ==', EncodingUtil.base64Encode(Blob.valueOf('a')), '\'YQ==\' ;; EncodingUtil.base64Encode(Blob.valueOf(\'a\'))');
        Assert.areEqual('a', EncodingUtil.base64Decode('YQ==').toString(), '\'a\' ;; EncodingUtil.base64Decode(\'YQ==\').toString()');
    }
}
