@IsTest
private class ProbeLibPatternSplit {
    @IsTest
    static void check() {
        Assert.areEqual(3, Pattern.compile(',\\s*').split('a, b,c').size(), 'areEqual(3, Pattern.compile(\',\\\\s*\').split(\'a, b,c\').size())');
    }
}
