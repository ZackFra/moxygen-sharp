@IsTest
private class ProbeLibMd5 {
    @IsTest
    static void check() {
        Assert.areEqual('900150983cd24fb0d6963f7d28e17f72', EncodingUtil.convertToHex(Crypto.generateDigest('MD5', Blob.valueOf('abc'))), 'areEqual(\'900150983cd24fb0d6963f7d28e17f72\', EncodingUtil.convertToHex(Crypto.generateDigest(\'MD5\', Blob.valueOf(\'abc\'))))');
    }
}
