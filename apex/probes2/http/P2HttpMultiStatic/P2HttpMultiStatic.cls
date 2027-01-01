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
        Assert.isTrue(new Http().send(req).getBody().contains('CsvA'), 'new Http().send(req).getBody().contains(\'CsvA\')');
    }
}
