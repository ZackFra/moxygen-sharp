@IsTest
private class P2CryHexCase {
    @IsTest
    static void check() {
        Assert.areEqual('ff00', EncodingUtil.convertToHex(EncodingUtil.convertFromHex('FF00')), '\'ff00\' ;; EncodingUtil.convertToHex(EncodingUtil.convertFromHex(\'FF00\'))');
    }
}
