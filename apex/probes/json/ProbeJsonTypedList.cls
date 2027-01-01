@IsTest
private class ProbeJsonTypedList {
    @IsTest
    static void check() {
        List<Integer> l = (List<Integer>) JSON.deserialize('[4,5]', List<Integer>.class);
        Assert.areEqual(5, l[1], 'areEqual(5, l[1])');
    }
}
