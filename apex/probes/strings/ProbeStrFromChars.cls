@IsTest
private class ProbeStrFromChars {
    @IsTest
    static void check() {
        Assert.areEqual('AB', String.fromCharArray(new List<Integer>{65, 66}), 'areEqual(\'AB\', String.fromCharArray(new List<Integer>{65, 66}))');
        Assert.areEqual(65, 'A'.charAt(0), 'areEqual(65, \'A\'.charAt(0))');
    }
}
