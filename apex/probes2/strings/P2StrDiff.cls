@IsTest
private class P2StrDiff {
    @IsTest
    static void check() {
        Assert.areEqual('xyz', 'abc'.difference('abxyz'), '\'xyz\' ;; \'abc\'.difference(\'abxyz\')');
        Assert.areEqual(2, 'abc'.indexOfDifference('abx'), '2 ;; \'abc\'.indexOfDifference(\'abx\')');
        Assert.areEqual('ab', String.getCommonPrefix(new List<String>{'abc', 'abd'}), '\'ab\' ;; String.getCommonPrefix(new List<String>{\'abc\', \'abd\'})');
    }
}
