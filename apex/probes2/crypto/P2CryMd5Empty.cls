@IsTest
private class P2CryMd5Empty {
    @IsTest
    static void check() {
        Assert.areEqual('d41d8cd98f00b204e9800998ecf8427e', EncodingUtil.convertToHex(Crypto.generateDigest('MD5', Blob.valueOf(''))), '\'d41d8cd98f00b204e9800998ecf8427e\' ;; EncodingUtil.convertToHex(Crypto.generateDigest(\'MD5\', Blob.valueOf(\'\')))');
    }
}
