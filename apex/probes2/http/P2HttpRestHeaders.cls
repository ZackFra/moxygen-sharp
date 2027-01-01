@IsTest
private class P2HttpRestHeaders {
    @IsTest
    static void check() {
        RestRequest req = new RestRequest();
        RestResponse res = new RestResponse();
        RestContext.request = req;
        RestContext.response = res;
        req.addHeader('X-In', 'h');
        res.addHeader('X-Out', req.headers.get('X-In'));
        Assert.areEqual('h', RestContext.response.headers.get('X-Out'), '\'h\' ;; RestContext.response.headers.get(\'X-Out\')');
    }
}
