@IsTest
private class ProbeSynBreakContinue {
    @IsTest
    static void check() {
        Integer sum = 0;
        for (Integer i = 0; i < 10; i++) {
            if (i == 1) { continue; }
            if (i == 4) { break; }
            sum += i;
        }
        Assert.areEqual(5, sum, 'areEqual(5, sum)');
    }
}
