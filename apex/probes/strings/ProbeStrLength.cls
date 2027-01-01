@IsTest
private class ProbeStrLength {
    @IsTest
    static void check() {
        Assert.areEqual(5, 'hello'.length(), 'areEqual(5, \'hello\'.length())');
        Assert.areEqual(0, ''.length(), 'areEqual(0, \'\'.length())');
    }
}
