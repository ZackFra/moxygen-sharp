@IsTest
private class ProbeExStringId {
    @IsTest
    static void check() {
        Boolean hit = false;
        try { Id i = 'not-an-id'; } catch (StringException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
