@IsTest
private class ProbeSetToList {
    @IsTest
    static void check() {
        List<String> l = new List<String>(new Set<String>{'x'});
        Assert.areEqual('x', l[0], 'areEqual(\'x\', l[0])');
    }
}
