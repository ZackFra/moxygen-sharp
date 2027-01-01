@IsTest
private class ProbeListContains {
    @IsTest
    static void check() {
        List<String> l = new List<String>{'a', 'b'};
        Assert.isTrue(l.contains('b'));
        Assert.areEqual(1, l.indexOf('b'));
        Assert.areEqual(-1, l.indexOf('z'));
    }
}
