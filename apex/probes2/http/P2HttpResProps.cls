@IsTest
private class P2HttpResProps {
    @IsTest
    static void check() {
        HttpResponse res = new HttpResponse();
        res.setStatusCode(404);
        res.setStatus('Not Found');
        res.setBody('nope');
        res.setHeader('X-A', '1');
        Assert.areEqual(404, res.getStatusCode(), '404 ;; res.getStatusCode()');
        Assert.areEqual('Not Found', res.getStatus(), '\'Not Found\' ;; res.getStatus()');
        Assert.areEqual('nope', res.getBodyAsBlob().toString(), '\'nope\' ;; res.getBodyAsBlob().toString()');
        Assert.areEqual('1', res.getHeader('X-A'), '\'1\' ;; res.getHeader(\'X-A\')');
        Assert.isTrue(res.getHeaderKeys().contains('X-A'), 'res.getHeaderKeys().contains(\'X-A\')');
    }
}
