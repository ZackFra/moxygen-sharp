@IsTest
private class P2HttpReqDoc {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        Dom.Document d = new Dom.Document();
        d.createRootElement('root', null, null);
        req.setBodyDocument(d);
        Assert.areEqual('root', req.getBodyDocument().getRootElement().getName(), '\'root\' ;; req.getBodyDocument().getRootElement().getName()');
    }
}
