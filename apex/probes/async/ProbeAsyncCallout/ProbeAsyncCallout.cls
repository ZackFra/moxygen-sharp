@IsTest
private class ProbeAsyncCallout {
    @IsTest
    static void check() {
        Test.setMock(HttpCalloutMock.class, new ProbeMock());
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com');
        req.setMethod('GET');
        HttpResponse res = new Http().send(req);
        Assert.areEqual(200, res.getStatusCode(), 'areEqual(200, res.getStatusCode())');
        Assert.areEqual('GET', res.getBody(), 'areEqual(\'GET\', res.getBody())');
    }
}
