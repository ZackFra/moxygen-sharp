@IsTest
private class ProbeMapBasics {
    @IsTest
    static void check() {
        Map<String, Integer> m = new Map<String, Integer>{'a' => 1};
        m.put('b', 2);
        Assert.areEqual(2, m.size());
        Assert.areEqual(2, m.get('b'));
        Assert.isTrue(m.containsKey('a'));
        Assert.isNull(m.get('zz'));
    }
}
