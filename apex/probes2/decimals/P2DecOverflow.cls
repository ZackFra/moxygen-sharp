@IsTest
private class P2DecOverflow {
    @IsTest
    static void check() {
        Integer i = 2147483647;
        i++;
        Assert.areEqual(-2147483647 - 1, i, '-2147483647 - 1 ;; i');
    }
}
