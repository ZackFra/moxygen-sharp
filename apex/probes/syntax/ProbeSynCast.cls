@IsTest
private class ProbeSynCast {
    @IsTest
    static void check() {
        Object o = 'text';
        String s = (String) o;
        Assert.areEqual(4, s.length(), 'areEqual(4, s.length())');
    }
}
