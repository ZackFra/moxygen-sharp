@IsTest
private class P2HttpStatic {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        StaticResourceCalloutMock m = new StaticResourceCalloutMock();
        m.setStaticResource('P2Data');
        m.setStatusCode(202);
        m.setHeader('Content-Type', 'text/csv');
        Test.setMock(HttpCalloutMock.class, m);
        HttpResponse res = new Http().send(req);
        Assert.areEqual(202, res.getStatusCode(), '202 ;; res.getStatusCode()');
        Assert.areEqual('text/csv', res.getHeader('Content-Type'), '\'text/csv\' ;; res.getHeader(\'Content-Type\')');
    }
}
