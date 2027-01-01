@IsTest
private class P2HttpReqProps {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        req.setBody('body');
        req.setTimeout(5000);
        req.setCompressed(true);
        Assert.areEqual('https://example.com/api', req.getEndpoint(), '\'https://example.com/api\' ;; req.getEndpoint()');
        Assert.areEqual('GET', req.getMethod(), '\'GET\' ;; req.getMethod()');
        Assert.areEqual('body', req.getBody(), '\'body\' ;; req.getBody()');
        Assert.areEqual(4, req.getBodyAsBlob().size(), '4 ;; req.getBodyAsBlob().size()');
        Assert.isTrue(req.getCompressed(), 'req.getCompressed()');
    }
}
