@IsTest
private class P2HttpRestGet {
    @IsTest
    static void check() {
        RestRequest req = new RestRequest();
        RestResponse res = new RestResponse();
        RestContext.request = req;
        RestContext.response = res;
        req.requestURI = '/services/apexrest/svc/42';
        req.httpMethod = 'GET';
        req.addParameter('q', 'z');
        Assert.areEqual('42:z', Svc.get(), '\'42:z\' ;; Svc.get()');
    }
}
