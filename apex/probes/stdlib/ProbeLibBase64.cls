@IsTest
private class ProbeLibBase64 {
    @IsTest
    static void check() {
        Assert.areEqual('aGVsbG8=', EncodingUtil.base64Encode(Blob.valueOf('hello')), 'areEqual(\'aGVsbG8=\', EncodingUtil.base64Encode(Blob.valueOf(\'hello\')))');
        Assert.areEqual('hello', EncodingUtil.base64Decode('aGVsbG8=').toString(), 'areEqual(\'hello\', EncodingUtil.base64Decode(\'aGVsbG8=\').toString())');
    }
}
