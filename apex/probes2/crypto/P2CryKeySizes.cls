@IsTest
private class P2CryKeySizes {
    @IsTest
    static void check() {
        Assert.areEqual(16, Crypto.generateAesKey(128).size(), '16 ;; Crypto.generateAesKey(128).size()');
        Assert.areEqual(24, Crypto.generateAesKey(192).size(), '24 ;; Crypto.generateAesKey(192).size()');
        Assert.areEqual(32, Crypto.generateAesKey(256).size(), '32 ;; Crypto.generateAesKey(256).size()');
    }
}
