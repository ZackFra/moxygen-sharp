@IsTest
private class ProbeLibSha256 {
    @IsTest
    static void check() {
        Assert.areEqual('ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad', EncodingUtil.convertToHex(Crypto.generateDigest('SHA-256', Blob.valueOf('abc'))), 'areEqual(\'ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad\', EncodingUtil.convertToHex(Crypto.generateDigest(\'SHA-256\', Blob.valueOf(\'abc\'))))');
    }
}
