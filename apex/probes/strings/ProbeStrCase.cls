@IsTest
private class ProbeStrCase {
    @IsTest
    static void check() {
        Assert.areEqual('ABC', 'aBc'.toUpperCase(), 'areEqual(\'ABC\', \'aBc\'.toUpperCase())');
        Assert.areEqual('abc', 'aBc'.toLowerCase(), 'areEqual(\'abc\', \'aBc\'.toLowerCase())');
        Assert.areEqual('Abc', 'abc'.capitalize(), 'areEqual(\'Abc\', \'abc\'.capitalize())');
    }
}
