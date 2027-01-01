@IsTest
private class ProbeSetBasics {
    @IsTest
    static void check() {
        Set<String> s = new Set<String>{'a', 'b', 'a'};
        Assert.areEqual(2, s.size(), 'areEqual(2, s.size())');
        Assert.isFalse(s.add('a'), 'isFalse(s.add(\'a\'))');
        Assert.isTrue(s.remove('a'), 'isTrue(s.remove(\'a\'))');
        Assert.isFalse(s.contains('a'), 'isFalse(s.contains(\'a\'))');
    }
}
