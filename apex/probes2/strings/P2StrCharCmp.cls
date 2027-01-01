@IsTest
private class P2StrCharCmp {
    @IsTest
    static void check() {
        Assert.isTrue('abc' < 'abd', '\'abc\' < \'abd\'');
    }
}
