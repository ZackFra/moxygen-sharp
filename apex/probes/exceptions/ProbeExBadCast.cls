@IsTest
private class ProbeExBadCast {
    @IsTest
    static void check() {
        Object o = 'text';
        Boolean hit = false;
        try { Integer i = (Integer) o; } catch (TypeException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
