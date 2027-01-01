@IsTest
private class P2CryUrlDec {
    @IsTest
    static void check() {
        Assert.areEqual('a b&c', EncodingUtil.urlDecode('a+b%26c', 'UTF-8'), '\'a b&c\' ;; EncodingUtil.urlDecode(\'a+b%26c\', \'UTF-8\')');
        Assert.areEqual('%C3%A9', EncodingUtil.urlEncode('é', 'UTF-8'), '\'%C3%A9\' ;; EncodingUtil.urlEncode(\'é\', \'UTF-8\')');
    }
}
