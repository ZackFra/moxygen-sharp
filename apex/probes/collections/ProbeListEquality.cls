@IsTest
private class ProbeListEquality {
    @IsTest
    static void check() {
        Assert.isTrue(new List<Integer>{1, 2} == new List<Integer>{1, 2});
    }
}
