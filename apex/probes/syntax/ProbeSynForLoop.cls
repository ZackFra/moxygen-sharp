@IsTest
private class ProbeSynForLoop {
    @IsTest
    static void check() {
        Integer sum = 0;
        for (Integer i = 1; i <= 5; i++) { sum += i; }
        Assert.areEqual(15, sum, 'areEqual(15, sum)');
    }
}
