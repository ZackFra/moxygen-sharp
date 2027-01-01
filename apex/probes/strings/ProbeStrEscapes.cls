@IsTest
private class ProbeStrEscapes {
    @IsTest
    static void check() {
        Assert.areEqual(3, 'a\'b'.length(), 'areEqual(3, \'a\\\'b\'.length())');
        Assert.areEqual(3, 'a\nb'.length(), 'areEqual(3, \'a\\nb\'.length())');
        Assert.areEqual(2, 'a\\'.length(), 'areEqual(2, \'a\\\\\'.length())');
    }
}
