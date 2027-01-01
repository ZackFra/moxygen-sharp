@IsTest
private class ProbeLibUrlEncode {
    @IsTest
    static void check() {
        Assert.areEqual('a+b%26c', EncodingUtil.urlEncode('a b&c', 'UTF-8'), 'areEqual(\'a+b%26c\', EncodingUtil.urlEncode(\'a b&c\', \'UTF-8\'))');
        Assert.areEqual('a b', EncodingUtil.urlDecode('a%20b', 'UTF-8'), 'areEqual(\'a b\', EncodingUtil.urlDecode(\'a%20b\', \'UTF-8\'))');
    }
}
