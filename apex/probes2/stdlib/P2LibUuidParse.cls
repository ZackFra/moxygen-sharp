@IsTest
private class P2LibUuidParse {
    @IsTest
    static void check() {
        String s = 'f47ac10b-58cc-4372-a567-0e02b2c3d479';
        UUID u = UUID.fromString(s);
        Assert.areEqual(s, u.toString(), 's ;; u.toString()');
        Assert.isTrue(u.equals(UUID.fromString(s)), 'u.equals(UUID.fromString(s))');
        Assert.areEqual(u.hashCode(), UUID.fromString(s).hashCode(), 'u.hashCode() ;; UUID.fromString(s).hashCode()');
    }
}
