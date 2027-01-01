@IsTest
private class P2RefCallThrow {
    @IsTest
    static void check() {
        Callable c = new C();
        { Boolean thrown_ = false; try { c.call('bad', new Map<String, Object>()); } catch (ExtensionMalformedCallException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected ExtensionMalformedCallException: c.call(\'bad\', new Map<String, Object>());'); }
    }

    class ExtensionMalformedCallException extends Exception {}
    class C implements Callable { public Object call(String a, Map<String, Object> m) { throw new ExtensionMalformedCallException(a); } }
}
