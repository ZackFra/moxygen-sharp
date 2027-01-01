@IsTest
private class P2LibBlobUtf8 {
    @IsTest
    static void check() {
        Assert.areEqual(2, Blob.valueOf('é').size(), '2 ;; Blob.valueOf(\'é\').size()');
        Assert.areEqual('é', Blob.valueOf('é').toString(), '\'é\' ;; Blob.valueOf(\'é\').toString()');
        Assert.areEqual(0, Blob.valueOf('').size(), '0 ;; Blob.valueOf(\'\').size()');
    }
}
