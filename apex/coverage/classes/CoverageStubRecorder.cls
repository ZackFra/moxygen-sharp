@IsTest
public class CoverageStubRecorder implements System.StubProvider {
    public Object stubbed;
    public String method;
    public Type returnType;
    public List<Type> paramTypes;
    public List<String> paramNames;
    public List<Object> args;
    public Integer calls = 0;
    public Object reply;

    public Object handleMethodCall(Object stubbedObject, String stubbedMethodName, Type returnType, List<Type> listOfParamTypes, List<String> listOfParamNames, List<Object> listOfArgs) {
        this.stubbed = stubbedObject;
        this.method = stubbedMethodName;
        this.returnType = returnType;
        this.paramTypes = listOfParamTypes;
        this.paramNames = listOfParamNames;
        this.args = listOfArgs;
        this.calls++;
        return reply;
    }
}
