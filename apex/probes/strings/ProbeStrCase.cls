@IsTest
private class ProbeStrCase {
    @IsTest
    static void check() {
        Assert.areEqual('ABC', 'aBc'.toUpperCase());
        Assert.areEqual('abc', 'aBc'.toLowerCase());
        Assert.areEqual('Abc', 'abc'.capitalize());
    }
}
