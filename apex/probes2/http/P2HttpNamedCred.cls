@IsTest
private class P2HttpNamedCred {
    @IsTest
    static void check() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/api');
        req.setMethod('GET');
        req.setEndpoint('callout:My_Cred/path');
        Assert.areEqual('callout:My_Cred/path', req.getEndpoint(), '\'callout:My_Cred/path\' ;; req.getEndpoint()');
    }
}
