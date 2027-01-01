@IsTest
private class ProbeSynDoWhile {
    @IsTest
    static void check() {
        Integer i = 10;
        do { i++; } while (i < 5);
        Assert.areEqual(11, i, 'areEqual(11, i)');
    }
}
