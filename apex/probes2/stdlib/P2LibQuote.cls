@IsTest
private class P2LibQuote {
    @IsTest
    static void check() {
        Assert.isTrue(Pattern.matches(Pattern.quote('a.b*'), 'a.b*'), 'Pattern.matches(Pattern.quote(\'a.b*\'), \'a.b*\')');
        Assert.isFalse(Pattern.matches('a', 'ab'), 'Pattern.matches(\'a\', \'ab\')');
    }
}
