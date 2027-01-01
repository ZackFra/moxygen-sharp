@IsTest
private class ProbeSynTernary {
    @IsTest
    static void check() {
        Integer x = 4;
        Assert.areEqual('even', Math.mod(x, 2) == 0 ? 'even' : 'odd', 'areEqual(\'even\', Math.mod(x, 2) == 0 ? \'even\' : \'odd\')');
    }
}
