@IsTest
private class P2CrySha3 {
    @IsTest
    static void check() {
        Assert.areEqual(32, Crypto.generateDigest('SHA3-256', Blob.valueOf('abc')).size(), '32 ;; Crypto.generateDigest(\'SHA3-256\', Blob.valueOf(\'abc\')).size()');
    }
}
