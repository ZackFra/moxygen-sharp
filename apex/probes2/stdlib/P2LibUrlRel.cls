@IsTest
private class P2LibUrlRel {
    @IsTest
    static void check() {
        Url u = new Url(new Url('https://example.com/a/b'), 'c');
        Assert.areEqual('/a/c', u.getPath(), '\'/a/c\' ;; u.getPath()');
    }
}
