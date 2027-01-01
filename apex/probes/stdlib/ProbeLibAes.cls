@IsTest
private class ProbeLibAes {
    @IsTest
    static void check() {
        Blob key = Crypto.generateAesKey(128);
        Blob enc = Crypto.encryptWithManagedIV('AES128', key, Blob.valueOf('secret'));
        Assert.areEqual('secret', Crypto.decryptWithManagedIV('AES128', key, enc).toString(), 'areEqual(\'secret\', Crypto.decryptWithManagedIV(\'AES128\', key, enc).toString())');
    }
}
