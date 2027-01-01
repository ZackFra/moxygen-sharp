@IsTest
private class ProbeSynCaseInsensitive {
    @IsTest
    static void check() {
        Integer myVar = 3;
        Assert.areEqual(3, MYVAR, 'areEqual(3, MYVAR)');
        Assert.areEqual('A', 'a'.TOUPPERCASE(), 'areEqual(\'A\', \'a\'.TOUPPERCASE())');
    }
}
