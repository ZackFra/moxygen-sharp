@IsTest
private class ProbeExMath {
    @IsTest
    static void check() {
        Integer z = 0;
        Boolean hit = false;
        try { Integer r = 1 / z; } catch (MathException e) { hit = true; }
        Assert.isTrue(hit, 'isTrue(hit)');
    }
}
