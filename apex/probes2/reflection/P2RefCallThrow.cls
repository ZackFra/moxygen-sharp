@IsTest
private class P2RefCallThrow {
    @IsTest
    static void check() {
        Callable c = new C();
        { Boolean thrownFlag = false; try { c.call('bad', new Map<String, Object>()); } catch (ExtensionMalformedCallException caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected ExtensionMalformedCallException: c.call(\'bad\', new Map<String, Object>());'); }
    }

    class ExtensionMalformedCallException extends Exception {}
    class C implements Callable { public Object call(String a, Map<String, Object> m) { throw new ExtensionMalformedCallException(a); } }
}
