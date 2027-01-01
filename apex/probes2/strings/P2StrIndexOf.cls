@IsTest
private class P2StrIndexOf {
    @IsTest
    static void check() {
        Assert.areEqual(3, 'abcabc'.indexOf('a', 1), '3 ;; \'abcabc\'.indexOf(\'a\', 1)');
        Assert.areEqual(3, 'abcabc'.lastIndexOf('a'), '3 ;; \'abcabc\'.lastIndexOf(\'a\')');
        Assert.areEqual(-1, 'abc'.indexOf('z'), '-1 ;; \'abc\'.indexOf(\'z\')');
        Assert.areEqual(2, 'aXb'.indexOfIgnoreCase('B'), '2 ;; \'aXb\'.indexOfIgnoreCase(\'B\')');
    }
}
