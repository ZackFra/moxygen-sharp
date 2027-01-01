@IsTest
private class ProbeLibHex {
    @IsTest
    static void check() {
        Assert.areEqual('4142', EncodingUtil.convertToHex(Blob.valueOf('AB')), 'areEqual(\'4142\', EncodingUtil.convertToHex(Blob.valueOf(\'AB\')))');
        Assert.areEqual('AB', EncodingUtil.convertFromHex('4142').toString(), 'areEqual(\'AB\', EncodingUtil.convertFromHex(\'4142\').toString())');
    }
}
