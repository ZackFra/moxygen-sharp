@IsTest
private class ProbeExCause {
    @IsTest
    static void check() {
        Exception caught;
        try { throw new MyException('outer', new MyException('inner')); } catch (Exception e) { caught = e; }
        Assert.areEqual('inner', caught.getCause().getMessage(), 'areEqual(\'inner\', caught.getCause().getMessage())');
    }

    class MyException extends Exception {}
}
