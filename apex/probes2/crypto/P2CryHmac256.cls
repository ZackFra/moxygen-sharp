@IsTest
private class P2CryHmac256 {
    @IsTest
    static void check() {
        Assert.areEqual('f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8', EncodingUtil.convertToHex(Crypto.generateMac('HmacSHA256', Blob.valueOf('The quick brown fox jumps over the lazy dog'), Blob.valueOf('key'))), '\'f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8\' ;; EncodingUtil.convertToHex(Crypto.generateMac(\'HmacSHA256\', Blob.valueOf(\'The quick brown fox jumps over the lazy dog\'), Blob.valueOf(\'key\')))');
    }
}
