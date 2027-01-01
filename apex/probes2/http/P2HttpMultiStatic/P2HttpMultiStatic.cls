@IsTest
private class P2HttpMultiStatic {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        MultiStaticResourceCalloutMock m = new MultiStaticResourceCalloutMock();
        m.setStaticResource('https://example.com/api', 'P2Data');
        m.setStatusCode(200);
        m.setHeader('Content-Type', 'text/csv');
        Test.setMock(HttpCalloutMock.class, m);
        // The static resource does not exist in the org.
        String message;
        try { new Http().send(req); } catch (NullPointerException caughtEx) { message = caughtEx.getMessage(); }
        Assert.areEqual('Static Resource not found: P2Data', message, 'missing static resource');
    }
}
