@IsTest
private class ProbeMapKeysValues {
    @IsTest
    static void check() {
        Map<String, Integer> m = new Map<String, Integer>{'a' => 1, 'b' => 2};
        Assert.isTrue(m.keySet().contains('b'), 'isTrue(m.keySet().contains(\'b\'))');
        Integer sum = 0;
        for (Integer v : m.values()) { sum += v; }
        Assert.areEqual(3, sum, 'areEqual(3, sum)');
    }
}
