@IsTest
private class P2LibUrlFile {
    @IsTest
    static void check() {
        Url u = new Url('http://user@example.com/a?x=1');
        Assert.areEqual('/a?x=1', u.getFile(), '\'/a?x=1\' ;; u.getFile()');
        Assert.areEqual('user', u.getUserInfo(), '\'user\' ;; u.getUserInfo()');
        Assert.areEqual('user@example.com', u.getAuthority(), '\'user@example.com\' ;; u.getAuthority()');
    }
}
