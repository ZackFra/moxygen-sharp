@IsTest
private class ProbeSynRecursion {
    @IsTest
    static void check() {
        Assert.areEqual(120, fact(5), 'areEqual(120, fact(5))');
    }

    static Integer fact(Integer n) { return n <= 1 ? 1 : n * fact(n - 1); }
}
