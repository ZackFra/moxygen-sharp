@IsTest
private class ProbeClsCallable {
    @IsTest
    static void check() {
        Callable c = new Echo();
        Assert.areEqual('ping', c.call('ping', new Map<String, Object>()), 'areEqual(\'ping\', c.call(\'ping\', new Map<String, Object>()))');
    }

    class Echo implements Callable {
        public Object call(String action, Map<String, Object> args) { return action; }
    }
}
