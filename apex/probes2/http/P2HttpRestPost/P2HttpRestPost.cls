@IsTest
private class P2HttpRestPost {
    @IsTest
    static void check() {
        RestRequest req = new RestRequest();
        RestResponse res = new RestResponse();
        RestContext.request = req;
        RestContext.response = res;
        req.requestBody = Blob.valueOf('{"Name":"posted"}');
        Svc.post();
        Assert.areEqual(201, res.statusCode, '201 ;; res.statusCode');
        Assert.areEqual('posted', [SELECT Name FROM Account].Name, '\'posted\' ;; [SELECT Name FROM Account].Name');
        Assert.areEqual('ok', res.responseBody.toString(), '\'ok\' ;; res.responseBody.toString()');
    }
}
