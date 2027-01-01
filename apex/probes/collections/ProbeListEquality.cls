@IsTest
private class ProbeListEquality {
    @IsTest
    static void check() {
        List<Integer> a = new List<Integer>{1, 2};
        List<Integer> b = new List<Integer>{1, 2};
        Assert.isTrue(a == b, 'isTrue(a == b)');
    }
}
