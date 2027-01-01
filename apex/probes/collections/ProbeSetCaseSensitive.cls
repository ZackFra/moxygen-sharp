@IsTest
private class ProbeSetCaseSensitive {
    @IsTest
    static void check() {
        Set<String> s = new Set<String>{'a', 'A'};
        Assert.areEqual(2, s.size(), 'areEqual(2, s.size())');
    }
}
