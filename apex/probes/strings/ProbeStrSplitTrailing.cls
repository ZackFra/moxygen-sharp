@IsTest
private class ProbeStrSplitTrailing {
    @IsTest
    static void check() {
        Assert.areEqual(2, 'a,b,,'.split(',').size(), 'areEqual(2, \'a,b,,\'.split(\',\').size())');
    }
}
