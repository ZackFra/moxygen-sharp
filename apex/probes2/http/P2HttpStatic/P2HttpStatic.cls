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
        // The static resource does not exist in the org.
        String message;
        try { new Http().send(req); } catch (NullPointerException caughtEx) { message = caughtEx.getMessage(); }
        Assert.areEqual('Static Resource not found: P2Data', message, 'missing static resource');
    }
}
