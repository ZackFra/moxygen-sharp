@IsTest
private class P2DtSort {
    @IsTest
    static void check() {
        List<Date> l = new List<Date>{Date.newInstance(2024, 5, 1), Date.newInstance(2023, 5, 1)};
        l.sort();
        Assert.areEqual(2023, l[0].year(), '2023 ;; l[0].year()');
    }
}
