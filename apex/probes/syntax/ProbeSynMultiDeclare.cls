@IsTest
private class ProbeSynMultiDeclare {
    @IsTest
    static void check() {
        Integer a = 1, b = 2;
        Assert.areEqual(3, a + b, 'areEqual(3, a + b)');
    }
}
