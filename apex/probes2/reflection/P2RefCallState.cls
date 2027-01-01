@IsTest
private class P2RefCallState {
    @IsTest
    static void check() {
        Callable c = new C();
        c.call('x', null);
        Assert.areEqual(2, c.call('x', null), '2 ;; c.call(\'x\', null)');
    }

    class C implements System.Callable { Integer n = 0; public Object call(String a, Map<String, Object> m) { return ++n; } }
}
