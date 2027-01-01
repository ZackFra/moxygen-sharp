@IsTest
private class P2CryAesIv {
    @IsTest
    static void check() {
        Blob k = Blob.valueOf('0123456789abcdef');
        Blob iv = Blob.valueOf('fedcba9876543210');
        Blob e = Crypto.encrypt('AES128', k, iv, Blob.valueOf('hello'));
        Assert.areEqual(16, e.size(), '16 ;; e.size()');
        Assert.areEqual('hello', Crypto.decrypt('AES128', k, iv, e).toString(), '\'hello\' ;; Crypto.decrypt(\'AES128\', k, iv, e).toString()');
    }
}
