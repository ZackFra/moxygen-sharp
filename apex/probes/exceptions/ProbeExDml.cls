@IsTest
private class ProbeExDml {
    @IsTest
    static void check() {
        Boolean hit = false;
        try { insert new Account(); } catch (DmlException e) { hit = true; Assert.areEqual(1, e.getNumDml(), 'areEqual(1, e.getNumDml())'); }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
