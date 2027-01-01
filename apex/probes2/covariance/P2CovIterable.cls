@IsTest
private class P2CovIterable {
    @IsTest
    static void check() {
        Integer n = 0;
        Iterable<String> it = new List<String>{'a', 'b'};
        for (String o : it) n++;
        Assert.areEqual(2, n, '2 ;; n');
    }
}
