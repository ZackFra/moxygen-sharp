@IsTest
private class ProbeExTypeName {
    @IsTest
    static void check() {
        Exception e = new MyException('a');
        Assert.isTrue(e.getTypeName().endsWith('MyException'), 'isTrue(e.getTypeName().endsWith(\'MyException\'))');
    }

    class MyException extends Exception {}
}
