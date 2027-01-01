@IsTest
private class P2HttpMockEcho {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        Test.setMock(HttpCalloutMock.class, new M());
        req.setHeader('X-In', 'abc');
        HttpResponse res = new Http().send(req);
        Assert.areEqual('abc', res.getBody(), '\'abc\' ;; res.getBody()');
        Assert.areEqual(1, Limits.getCallouts(), '1 ;; Limits.getCallouts()');
    }

    class M implements HttpCalloutMock {
        public HttpResponse respond(HttpRequest r) { HttpResponse s = new HttpResponse(); s.setStatusCode(200); s.setBody(r.getHeader('X-In')); return s; }
    }
}
