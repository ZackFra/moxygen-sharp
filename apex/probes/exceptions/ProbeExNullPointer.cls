@IsTest
private class ProbeExNullPointer {
    @IsTest
    static void check() {
        String s = null;
        Boolean hit = false;
        try { s.length(); } catch (NullPointerException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
