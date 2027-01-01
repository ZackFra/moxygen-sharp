@IsTest
private class ProbeExCustom {
    @IsTest
    static void check() {
        String msg;
        try { throw new MyException('boom'); } catch (MyException e) { msg = e.getMessage(); }
        Assert.areEqual('boom', msg, 'areEqual(\'boom\', msg)');
    }

    class MyException extends Exception {}
}
