@IsTest
private class ProbeStrFormat {
    @IsTest
    static void check() {
        Assert.areEqual('x and y', String.format('{0} and {1}', new List<String>{'x', 'y'}), 'areEqual(\'x and y\', String.format(\'{0} and {1}\', new List<String>{\'x\', \'y\'}))');
    }
}
