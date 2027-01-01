@IsTest
private class ProbeLibHttpRequest {
    @IsTest
    static void check() {
        HttpRequest r = new HttpRequest();
        r.setHeader('X-A', '1');
        r.setBody('body');
        Assert.areEqual('1', r.getHeader('X-A'), 'areEqual(\'1\', r.getHeader(\'X-A\'))');
        Assert.areEqual('body', r.getBody(), 'areEqual(\'body\', r.getBody())');
    }
}
