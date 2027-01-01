@IsTest
private class ProbeStrConcat {
    @IsTest
    static void check() {
        Assert.areEqual('n=5', 'n=' + 5, 'areEqual(\'n=5\', \'n=\' + 5)');
        String s = 'a';
        s += 'b';
        Assert.areEqual('ab', s, 'areEqual(\'ab\', s)');
    }
}
