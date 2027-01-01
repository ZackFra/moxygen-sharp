@IsTest
private class P2LibUrlSame {
    @IsTest
    static void check() {
        Assert.isFalse(new Url('https://example.com/a').sameFile(new Url('https://example.com/b')), 'different paths');
        Assert.isFalse(new Url('https://example.com/a').sameFile(new Url('http://example.com/a')), 'different protocols');
    }
}
