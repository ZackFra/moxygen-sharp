@IsTest
private class P2HttpNoMock {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        { Boolean thrown_ = false; try { new Http().send(req); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: new Http().send(req);'); }
    }
}
