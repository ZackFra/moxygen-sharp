@IsTest
private class P2HttpRestVerbs {
    @IsTest
    static void check() {
        RestRequest req = new RestRequest();
        RestResponse res = new RestResponse();
        RestContext.request = req;
        RestContext.response = res;
        Id i = Svc.put('nm');
        Svc.patch(i);
        Assert.areEqual('patched', [SELECT Description FROM Account].Description, '\'patched\' ;; [SELECT Description FROM Account].Description');
        req.requestURI = '/svc/' + i;
        Svc.del();
        Assert.areEqual(0, [SELECT COUNT() FROM Account], '0 ;; [SELECT COUNT() FROM Account]');
    }
}
