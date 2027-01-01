@IsTest
private class ProbeSynWhile {
    @IsTest
    static void check() {
        Integer i = 0;
        while (i < 3) { i++; }
        Assert.areEqual(3, i, 'areEqual(3, i)');
    }
}
