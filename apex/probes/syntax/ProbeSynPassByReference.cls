@IsTest
private class ProbeSynPassByReference {
    @IsTest
    static void check() {
        List<Integer> l = new List<Integer>();
        fill(l);
        Assert.areEqual(1, l.size(), 'areEqual(1, l.size())');
    }

    static void fill(List<Integer> target) { target.add(1); }
}
