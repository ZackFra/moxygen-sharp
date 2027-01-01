@IsTest
private class P2LibUrlParts {
    @IsTest
    static void check() {
        Url u = new Url('https://example.com:8443/a/b?x=1#frag');
        Assert.areEqual('https', u.getProtocol(), '\'https\' ;; u.getProtocol()');
        Assert.areEqual('example.com', u.getHost(), '\'example.com\' ;; u.getHost()');
        Assert.areEqual(8443, u.getPort(), '8443 ;; u.getPort()');
        Assert.areEqual('/a/b', u.getPath(), '\'/a/b\' ;; u.getPath()');
        Assert.areEqual('x=1', u.getQuery(), '\'x=1\' ;; u.getQuery()');
        Assert.areEqual('frag', u.getRef(), '\'frag\' ;; u.getRef()');
    }
}
