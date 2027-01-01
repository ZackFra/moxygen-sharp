@IsTest
private class ProbeSynIfElse {
    @IsTest
    static void check() {
        Integer x = 5;
        String r;
        if (x < 3) { r = 'low'; } else if (x < 10) { r = 'mid'; } else { r = 'high'; }
        Assert.areEqual('mid', r, 'areEqual(\'mid\', r)');
    }
}
