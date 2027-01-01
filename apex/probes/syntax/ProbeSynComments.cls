@IsTest
private class ProbeSynComments {
    @IsTest
    static void check() {
        // line comment
        /* block
           comment */
        Integer x = 1; // trailing
        Assert.areEqual(1, x, 'areEqual(1, x)');
    }
}
