@IsTest
private class ProbeStrIndexOf {
    @IsTest
    static void check() {
        String s = 'abcabc';
        Assert.areEqual(1, s.indexOf('b'));
        Assert.areEqual(4, s.indexOf('b', 2));
        Assert.areEqual(4, s.lastIndexOf('b'));
        Assert.areEqual(-1, s.indexOf('z'));
    }
}
