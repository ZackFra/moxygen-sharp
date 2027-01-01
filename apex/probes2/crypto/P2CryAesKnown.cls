@IsTest
private class P2CryAesKnown {
    @IsTest
    static void check() {
        Blob k = EncodingUtil.convertFromHex('2b7e151628aed2a6abf7158809cf4f3c');
        Blob iv = EncodingUtil.convertFromHex('000102030405060708090a0b0c0d0e0f');
        Blob e = Crypto.encrypt('AES128', k, iv, EncodingUtil.convertFromHex('6bc1bee22e409f96e93d7e117393172a'));
        Assert.areEqual('7649abac8119b246cee98e9b12e9197d', EncodingUtil.convertToHex(e).left(32), '\'7649abac8119b246cee98e9b12e9197d\' ;; EncodingUtil.convertToHex(e).left(32)');
    }
}
