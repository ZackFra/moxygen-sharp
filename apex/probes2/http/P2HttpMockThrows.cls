@IsTest
private class P2HttpMockThrows {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        Test.setMock(HttpCalloutMock.class, new M());
        { Boolean thrown_ = false; try { new Http().send(req); } catch (CalloutException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected CalloutException: new Http().send(req);'); }
    }

    class M implements HttpCalloutMock {
        public HttpResponse respond(HttpRequest r) { throw new CalloutException('down'); }
    }
}
