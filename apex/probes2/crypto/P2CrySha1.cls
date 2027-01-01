@IsTest
private class P2CrySha1 {
    @IsTest
    static void check() {
        Assert.areEqual('a9993e364706816aba3e25717850c26c9cd0d89d', EncodingUtil.convertToHex(Crypto.generateDigest('SHA1', Blob.valueOf('abc'))), '\'a9993e364706816aba3e25717850c26c9cd0d89d\' ;; EncodingUtil.convertToHex(Crypto.generateDigest(\'SHA1\', Blob.valueOf(\'abc\')))');
    }
}
