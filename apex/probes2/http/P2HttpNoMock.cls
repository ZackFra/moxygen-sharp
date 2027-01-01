@IsTest
private class P2HttpNoMock {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        { Boolean thrownFlag = false; try { new Http().send(req); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: new Http().send(req);'); }
    }
}
