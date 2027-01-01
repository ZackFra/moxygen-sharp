@IsTest
private class ProbeExSetMessage {
    @IsTest
    static void check() {
        MyException e = new MyException('a');
        e.setMessage('b');
        Assert.areEqual('b', e.getMessage(), 'areEqual(\'b\', e.getMessage())');
    }

    class MyException extends Exception {}
}
