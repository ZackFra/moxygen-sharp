@IsTest
private class P2HttpReqBlob {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        req.setBodyAsBlob(Blob.valueOf('bin'));
        Assert.areEqual('bin', req.getBody(), '\'bin\' ;; req.getBody()');
    }
}
