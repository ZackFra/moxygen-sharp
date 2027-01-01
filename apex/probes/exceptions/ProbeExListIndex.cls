@IsTest
private class ProbeExListIndex {
    @IsTest
    static void check() {
        List<Integer> l = new List<Integer>();
        Boolean hit = false;
        try { l.get(0); } catch (ListException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
