@IsTest
private class ProbeStrCountMatches {
    @IsTest
    static void check() {
        Assert.areEqual(3, 'banana'.countMatches('a'), 'areEqual(3, \'banana\'.countMatches(\'a\'))');
    }
}
