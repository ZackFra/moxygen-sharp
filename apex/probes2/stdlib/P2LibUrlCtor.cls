@IsTest
private class P2LibUrlCtor {
    @IsTest
    static void check() {
        Url u = new Url('https', 'example.com', 8080, '/p');
        Assert.areEqual('https://example.com:8080/p', u.toExternalForm(), '\'https://example.com:8080/p\' ;; u.toExternalForm()');
        Assert.areEqual('https://example.com/p', new Url('https', 'example.com', '/p').toExternalForm(), '\'https://example.com/p\' ;; new Url(\'https\', \'example.com\', \'/p\').toExternalForm()');
    }
}
