@IsTest
private class ProbeExFinallyNoCatch {
    @IsTest
    static void check() {
        String log = '';
        try { log += 't'; } finally { log += 'f'; }
        Assert.areEqual('tf', log, 'areEqual(\'tf\', log)');
    }
}
