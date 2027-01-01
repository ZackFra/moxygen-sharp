@IsTest
private class ProbeMapRemove {
    @IsTest
    static void check() {
        Map<String, Integer> m = new Map<String, Integer>{'a' => 1};
        Assert.areEqual(1, m.put('a', 5), 'areEqual(1, m.put(\'a\', 5))');
        Assert.areEqual(5, m.remove('a'), 'areEqual(5, m.remove(\'a\'))');
        Assert.isTrue(m.isEmpty(), 'isTrue(m.isEmpty())');
    }
}
