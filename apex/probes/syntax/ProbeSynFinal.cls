@IsTest
private class ProbeSynFinal {
    @IsTest
    static void check() {
        Assert.areEqual(10, LIMIT_VALUE, 'areEqual(10, LIMIT_VALUE)');
    }

    static final Integer LIMIT_VALUE = 10;
}
