@IsTest
private class ProbeSetAlgebra {
    @IsTest
    static void check() {
        Set<Integer> s = new Set<Integer>{1, 2, 3};
        Assert.isTrue(s.containsAll(new List<Integer>{1, 2}), 'isTrue(s.containsAll(new List<Integer>{1, 2}))');
        s.retainAll(new Set<Integer>{2, 3, 4});
        Assert.areEqual(2, s.size(), 'areEqual(2, s.size())');
        s.removeAll(new Set<Integer>{3});
        Assert.areEqual(1, s.size(), 'areEqual(1, s.size())');
    }
}
