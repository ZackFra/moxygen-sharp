@IsTest
private class ProbeExFinally {
    @IsTest
    static void check() {
        String log = '';
        try { log += 't'; throw new MyException('x'); } catch (Exception e) { log += 'c'; } finally { log += 'f'; }
        Assert.areEqual('tcf', log, 'areEqual(\'tcf\', log)');
    }

    class MyException extends Exception {}
}
