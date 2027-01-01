@IsTest
private class P2CrySha512 {
    @IsTest
    static void check() {
        Assert.areEqual('ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f', EncodingUtil.convertToHex(Crypto.generateDigest('SHA-512', Blob.valueOf('abc'))), '\'ddaf35a193617abacc417349ae20413112e6fa4e89a97ea20a9eeee64b55d39a2192992a274fc1a836ba3c23a3feebbd454d4423643ce80e2a9ac94fa54ca49f\' ;; EncodingUtil.convertToHex(Crypto.generateDigest(\'SHA-512\', Blob.valueOf(\'abc\')))');
    }
}
