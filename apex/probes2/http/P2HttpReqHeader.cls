@IsTest
private class P2HttpReqHeader {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        req.setHeader('X-Test', 'v');
        Assert.areEqual('v', req.getHeader('X-Test'), '\'v\' ;; req.getHeader(\'X-Test\')');
        Assert.isNull(req.getHeader('X-None'), 'req.getHeader(\'X-None\')');
    }
}
