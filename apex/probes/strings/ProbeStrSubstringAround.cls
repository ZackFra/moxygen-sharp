@IsTest
private class ProbeStrSubstringAround {
    @IsTest
    static void check() {
        Assert.areEqual('user', 'user@example.com'.substringBefore('@'), 'areEqual(\'user\', \'user@example.com\'.substringBefore(\'@\'))');
        Assert.areEqual('example.com', 'user@example.com'.substringAfter('@'), 'areEqual(\'example.com\', \'user@example.com\'.substringAfter(\'@\'))');
        Assert.areEqual('b', 'a[b]c'.substringBetween('[', ']'), 'areEqual(\'b\', \'a[b]c\'.substringBetween(\'[\', \']\'))');
    }
}
