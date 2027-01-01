@IsTest
private class ProbeLibHmac {
    @IsTest
    static void check() {
        Blob mac = Crypto.generateMac('hmacSHA256', Blob.valueOf('The quick brown fox jumps over the lazy dog'), Blob.valueOf('key'));
        Assert.areEqual('f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8', EncodingUtil.convertToHex(mac), 'areEqual(\'f7bc83f430538424b13298e6aa6fb143ef4d59a14946175997479dbc2d1a3cd8\', EncodingUtil.convertToHex(mac))');
    }
}
