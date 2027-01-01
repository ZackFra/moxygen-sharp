@IsTest
private class ProbeExIllegalArgument {
    @IsTest
    static void check() {
        String msg;
        try { throw new IllegalArgumentException('bad arg'); } catch (IllegalArgumentException e) { msg = e.getMessage(); }
        Assert.areEqual('bad arg', msg, 'areEqual(\'bad arg\', msg)');
    }
}
