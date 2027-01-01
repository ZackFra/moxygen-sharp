@IsTest
private class ProbeSynStaticInit {
    @IsTest
    static void check() {
        Assert.areEqual(42, answer, 'areEqual(42, answer)');
    }

    static Integer answer;
    static { answer = 42; }
}
