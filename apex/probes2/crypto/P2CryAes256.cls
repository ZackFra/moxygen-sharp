@IsTest
private class P2CryAes256 {
    @IsTest
    static void check() {
        Blob k = Crypto.generateAesKey(256);
        Blob e = Crypto.encryptWithManagedIV('AES256', k, Blob.valueOf('hello'));
        Assert.areEqual(32, e.size(), '32 ;; e.size()');
        Assert.areEqual('hello', Crypto.decryptWithManagedIV('AES256', k, e).toString(), '\'hello\' ;; Crypto.decryptWithManagedIV(\'AES256\', k, e).toString()');
    }
}
