@IsTest
private class ProbeListArraySyntax {
    @IsTest
    static void check() {
        String[] arr = new String[3];
        arr[1] = 'x';
        Assert.areEqual(3, arr.size(), 'areEqual(3, arr.size())');
        Assert.areEqual('x', arr[1], 'areEqual(\'x\', arr[1])');
        Assert.isNull(arr[0], 'isNull(arr[0])');
    }
}
