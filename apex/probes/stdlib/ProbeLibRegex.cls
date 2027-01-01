@IsTest
private class ProbeLibRegex {
    @IsTest
    static void check() {
        Assert.isTrue(Pattern.matches('[a-z]+[0-9]', 'abc1'));
        Assert.isFalse(Pattern.matches('[a-z]+', 'abc1'));
    }
}
