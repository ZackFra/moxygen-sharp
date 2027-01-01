@IsTest
private class ProbeLibMatcher {
    @IsTest
    static void check() {
        Matcher m = Pattern.compile('(\\w+)@(\\w+)').matcher('bob@home');
        Assert.isTrue(m.find(), 'isTrue(m.find())');
        Assert.areEqual('bob', m.group(1), 'areEqual(\'bob\', m.group(1))');
        Assert.areEqual('home', m.group(2), 'areEqual(\'home\', m.group(2))');
        Assert.areEqual(2, m.groupCount(), 'areEqual(2, m.groupCount())');
    }
}
