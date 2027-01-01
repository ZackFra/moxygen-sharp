@IsTest
private class ProbeMapPutAll {
    @IsTest
    static void check() {
        Map<String, Integer> m = new Map<String, Integer>();
        m.putAll(new Map<String, Integer>{'a' => 1});
        Map<String, Integer> c = new Map<String, Integer>(m);
        Assert.areEqual(1, c.get('a'), 'areEqual(1, c.get(\'a\'))');
    }
}
