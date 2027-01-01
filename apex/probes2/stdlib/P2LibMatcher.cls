@IsTest
private class P2LibMatcher {
    @IsTest
    static void check() {
        Matcher m = Pattern.compile('(?i)a(\\d)').matcher('A1 a2 b3');
        Assert.isTrue(m.find(), 'm.find()');
        Assert.areEqual('1', m.group(1), '\'1\' ;; m.group(1)');
        Assert.areEqual(0, m.start(), '0 ;; m.start()');
        Assert.areEqual(2, m.end(), '2 ;; m.end()');
        Assert.isTrue(m.find(), 'm.find()');
        Assert.isFalse(m.find(), 'm.find()');
        Assert.areEqual('x x b3', Pattern.compile('(?i)a\\d').matcher('A1 a2 b3').replaceAll('x'), '\'x x b3\' ;; Pattern.compile(\'(?i)a\\\\d\').matcher(\'A1 a2 b3\').replaceAll(\'x\')');
    }
}
