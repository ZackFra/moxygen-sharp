@IsTest
private class P2HttpMockState {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        M m = new M();
        Test.setMock(HttpCalloutMock.class, m);
        new Http().send(req);
        Assert.areEqual(2, new Http().send(req).getStatusCode() - 200, '2 ;; new Http().send(req).getStatusCode() - 200');
    }

    class M implements HttpCalloutMock {
        Integer n = 0;
        public HttpResponse respond(HttpRequest r) { HttpResponse s = new HttpResponse(); s.setStatusCode(200 + (++n)); return s; }
    }
}
