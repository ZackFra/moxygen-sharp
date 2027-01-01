@IsTest
private class ProbeListComparator {
    @IsTest
    static void check() {
        List<String> l = new List<String>{'ccc', 'a', 'bb'};
        l.sort(new ByLength());
        Assert.areEqual('a', l[0], 'areEqual(\'a\', l[0])');
    }

    class ByLength implements Comparator<String> {
        public Integer compare(String a, String b) { return a.length() - b.length(); }
    }
}
