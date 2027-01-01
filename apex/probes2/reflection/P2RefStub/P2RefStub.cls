@IsTest
private class P2RefStub {
    @IsTest
    static void check() {
        P2Thing s = (P2Thing) Test.createStub(P2Thing.class, new SP());
        Assert.areEqual('stub:hello:1', s.hello('x'), '\'stub:hello:1\' ;; s.hello(\'x\')');
    }

    class SP implements System.StubProvider {
        public Object handleMethodCall(Object stubbed, String method, Type ret, List<Type> types, List<String> names, List<Object> args) {
            return 'stub:' + method + ':' + args.size();
        }
    }
}
