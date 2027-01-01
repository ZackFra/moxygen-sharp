@IsTest
private class ProbeMapOfLists {
    @IsTest
    static void check() {
        Map<String, List<Integer>> m = new Map<String, List<Integer>>();
        m.put('k', new List<Integer>());
        m.get('k').add(7);
        Assert.areEqual(7, m.get('k')[0], 'areEqual(7, m.get(\'k\')[0])');
    }
}
