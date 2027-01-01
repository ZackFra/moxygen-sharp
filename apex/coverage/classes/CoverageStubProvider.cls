public class CoverageStubProvider implements StubProvider {
    public Object handleMethodCall(Object stub, String method, Type returnType, List<Type> paramTypes, List<String> paramNames, List<Object> args) {
        return 'pong ' + String.valueOf(args[0]);
    }
}
