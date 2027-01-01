@IsTest
private class ProbeExRethrow {
    @IsTest
    static void check() {
        Integer depth = 0;
        try {
            try { throw new MyException('x'); } catch (MyException e) { depth++; throw e; }
        } catch (MyException e) { depth++; }
        Assert.areEqual(2, depth, 'areEqual(2, depth)');
    }

    class MyException extends Exception {}
}
