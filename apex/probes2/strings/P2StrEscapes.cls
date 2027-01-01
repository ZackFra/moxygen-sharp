@IsTest
private class P2StrEscapes {
    @IsTest
    static void check() {
        Assert.areEqual('&lt;a&gt;&amp;', '<a>&'.escapeXml(), '\'&lt;a&gt;&amp;\' ;; \'<a>&\'.escapeXml()');
        Assert.areEqual('<a>&', '&lt;a&gt;&amp;'.unescapeXml(), '\'<a>&\' ;; \'&lt;a&gt;&amp;\'.unescapeXml()');
        Assert.areEqual('"a,b"', 'a,b'.escapeCsv(), '\'"a,b"\' ;; \'a,b\'.escapeCsv()');
        Assert.areEqual('a,b', '"a,b"'.unescapeCsv(), '\'a,b\' ;; \'"a,b"\'.unescapeCsv()');
        Assert.areEqual('a\\nb', 'a\nb'.escapeJava(), '\'a\\\\nb\' ;; \'a\\nb\'.escapeJava()');
    }
}
