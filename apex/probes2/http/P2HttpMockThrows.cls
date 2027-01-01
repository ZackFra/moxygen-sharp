@IsTest
private class P2HttpMockThrows {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        Test.setMock(HttpCalloutMock.class, new M());
        { Boolean wasThrown = false; try { new Http().send(req); } catch (CalloutException caughtEx) { wasThrown = true; } Assert.isTrue(wasThrown, 'expected CalloutException: new Http().send(req);'); }
    }

    class M implements HttpCalloutMock {
        public HttpResponse respond(HttpRequest r) { throw new CalloutException('down'); }
    }
}
