@IsTest
private class P2CryHmacSizes {
    @IsTest
    static void check() {
        Blob d = Blob.valueOf('d'); Blob k = Blob.valueOf('k');
        Assert.areEqual(16, Crypto.generateMac('hmacMD5', d, k).size(), '16 ;; Crypto.generateMac(\'hmacMD5\', d, k).size()');
        Assert.areEqual(20, Crypto.generateMac('hmacSHA1', d, k).size(), '20 ;; Crypto.generateMac(\'hmacSHA1\', d, k).size()');
        Assert.areEqual(48, Crypto.generateMac('hmacSHA384', d, k).size(), '48 ;; Crypto.generateMac(\'hmacSHA384\', d, k).size()');
        Assert.areEqual(64, Crypto.generateMac('hmacSHA512', d, k).size(), '64 ;; Crypto.generateMac(\'hmacSHA512\', d, k).size()');
    }
}
