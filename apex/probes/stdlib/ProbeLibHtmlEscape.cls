@IsTest
private class ProbeLibHtmlEscape {
    @IsTest
    static void check() {
        Assert.areEqual('&lt;b&gt;', '<b>'.escapeHtml4(), 'areEqual(\'&lt;b&gt;\', \'<b>\'.escapeHtml4())');
    }
}
