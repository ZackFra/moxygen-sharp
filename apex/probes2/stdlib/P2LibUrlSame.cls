@IsTest
private class P2LibUrlSame {
    @IsTest
    static void check() {
        Assert.isTrue(new Url('https://example.com/a#1').sameFile(new Url('https://example.com/a#2')), 'new Url(\'https://example.com/a#1\').sameFile(new Url(\'https://example.com/a#2\'))');
    }
}
