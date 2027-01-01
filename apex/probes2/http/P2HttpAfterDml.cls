@IsTest
private class P2HttpAfterDml {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        Test.setMock(HttpCalloutMock.class, new M());
        insert new Account(Name = 'a');
        { Boolean thrownFlag = false; try { new Http().send(req); } catch (CalloutException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected CalloutException: new Http().send(req);'); }
    }

    class M implements HttpCalloutMock {
        public HttpResponse respond(HttpRequest r) { return new HttpResponse(); }
    }
}
