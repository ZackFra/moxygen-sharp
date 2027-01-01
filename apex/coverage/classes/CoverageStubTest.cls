@IsTest
private class CoverageStubTest {
    public class InnerStubTarget {
        public String read() { return 'inner'; }
    }

    private static CoverageStubService stub(CoverageStubRecorder recorder) {
        return (CoverageStubService) Test.createStub(CoverageStubService.class, recorder);
    }

    @IsTest
    static void skipsConstructor() {
        CoverageStubService.constructed = 0;
        CoverageStubService service = stub(new CoverageStubRecorder());
        Assert.isNotNull(service);
        Assert.areEqual(0, CoverageStubService.constructed);
        Assert.isNull(service.label);
    }

    @IsTest
    static void forwardsCallDetails() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        recorder.reply = 'stubbed';
        Assert.areEqual('stubbed', service.describe(7, true));
        Assert.areEqual(recorder.stubbed, service);
        Assert.areEqual('describe', recorder.method);
        Assert.areEqual(String.class, recorder.returnType);
        Assert.areEqual('String', recorder.returnType.getName());
        Assert.areEqual(2, recorder.paramTypes.size());
        Assert.areEqual(Integer.class, recorder.paramTypes[0]);
        Assert.areEqual('Integer', recorder.paramTypes[0].getName());
        Assert.areEqual(Boolean.class, recorder.paramTypes[1]);
        Assert.areEqual('count', recorder.paramNames[0]);
        Assert.areEqual('flag', recorder.paramNames[1]);
        Assert.areEqual(7, recorder.args[0]);
        Assert.areEqual(true, recorder.args[1]);
    }

    @IsTest
    static void distinguishesOverloads() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        service.describe('x');
        Assert.areEqual('text', recorder.paramNames[0]);
        Assert.areEqual(String.class, recorder.paramTypes[0]);
        service.describe(3);
        Assert.areEqual('count', recorder.paramNames[0]);
        Assert.areEqual(Integer.class, recorder.paramTypes[0]);
        Assert.areEqual(2, recorder.calls);
    }

    @IsTest
    static void stubsInheritedAndInterfaceMethods() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        recorder.reply = 'stubbed';
        Assert.areEqual('stubbed', service.inherited('a'));
        Assert.areEqual('inherited', recorder.method);
        Assert.areEqual('prefix', recorder.paramNames[0]);
        CoverageStubBase parent = service;
        Assert.areEqual('stubbed', parent.overridden());
        Assert.areEqual('overridden', recorder.method);
        Assert.areEqual('stubbed', service.callGuarded());
        CoverageStub contract = service;
        Assert.areEqual('stubbed', contract.ping('a'));
        Assert.areEqual('ping', recorder.method);
        Assert.areEqual(4, recorder.calls);
    }

    @IsTest
    static void stubsVoidMethods() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        service.record('entry');
        Assert.areEqual('record', recorder.method);
        Assert.isTrue(recorder.returnType == void.class);
        Assert.isNull(service.label);
    }

    @IsTest
    static void returnsPrimitives() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        recorder.reply = 42;
        Assert.areEqual(42, service.count());
        Assert.areEqual(Integer.class, recorder.returnType);
        Assert.areEqual(42, service.optional());
        Assert.areEqual(Integer.class, recorder.returnType);
        Assert.areEqual(42, service.big());
        Assert.areEqual(Long.class, recorder.returnType);
        Assert.areEqual(42, service.amount());
        recorder.reply = 9.75;
        Assert.areEqual(9.75, service.amount());
        recorder.reply = true;
        Assert.isTrue(service.enabled());
        recorder.reply = Date.newInstance(2026, 2, 3);
        Assert.areEqual(Date.newInstance(2026, 2, 3), service.day());
        recorder.reply = UserInfo.getUserId();
        Assert.areEqual(UserInfo.getUserId(), service.recordId());
        recorder.reply = null;
        Assert.isNull(service.optional());
        Assert.isNull(service.ping('a'));
    }

    @IsTest
    static void returnsCollectionsAndRecords() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        recorder.reply = new List<String>{ 'a', 'b' };
        Assert.areEqual('b', service.names()[1]);
        Assert.areEqual(List<String>.class, recorder.returnType);
        Assert.areEqual('List<String>', recorder.returnType.getName());
        recorder.reply = new Set<Integer>{ 5 };
        Assert.isTrue(service.numbers().contains(5));
        recorder.reply = new Map<String, Integer>{ 'k' => 8 };
        Assert.areEqual(8, service.scores().get('k'));
        Assert.areEqual('Map<String,Integer>', recorder.returnType.getName());
        recorder.reply = new Account(Name = 'Stub');
        Assert.areEqual('Stub', service.account().Name);
        Assert.areEqual(Account.class, recorder.returnType);
        recorder.reply = new List<Account>{ new Account(Name = 'Row') };
        Assert.areEqual('Row', service.accounts()[0].Name);
        recorder.reply = service;
        Assert.areEqual(service.self(), service);
    }

    @IsTest
    static void rejectsMismatchedReturn() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        recorder.reply = 'not an account';
        Boolean failed = false;
        try {
            service.account();
        } catch (TypeException ex) {
            failed = true;
        }
        Assert.isTrue(failed);
    }

    @IsTest
    static void leavesOtherCallsAlone() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubService service = stub(recorder);
        Assert.areEqual('static', CoverageStubService.shared());
        Assert.areEqual('private', service.hidden());
        CoverageStubService real = new CoverageStubService('real');
        Assert.areEqual('real a', real.ping('a'));
        Assert.areEqual('child', real.overridden());
        Assert.areEqual('real guarded', real.callGuarded());
        real.record('changed');
        Assert.areEqual('changed', real.label);
        Assert.areEqual(0, recorder.calls);
    }

    @IsTest
    static void keepsJsonAndTypeLookup() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        Test.createStub(CoverageStubPlain.class, recorder);
        Type found = Type.forName('CoverageStubPlain');
        Assert.areEqual('CoverageStubPlain', found.getName());
        CoverageStubPlain plain = (CoverageStubPlain) found.newInstance();
        Assert.areEqual('plain', plain.read());
        String body = JSON.serialize(plain);
        Assert.areEqual('{"value":"plain"}', body);
        CoverageStubPlain restored = (CoverageStubPlain) JSON.deserialize(body, CoverageStubPlain.class);
        Assert.areEqual('plain', restored.read());
        Assert.areEqual(0, recorder.calls);
    }

    @IsTest
    static void stubsAbstractClasses() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        CoverageStubAbstract target = (CoverageStubAbstract) Test.createStub(CoverageStubAbstract.class, recorder);
        recorder.reply = 11;
        Assert.areEqual(11, target.compute(4));
        Assert.areEqual('compute', recorder.method);
        Assert.areEqual('input', recorder.paramNames[0]);
        Assert.areEqual(4, recorder.args[0]);
        recorder.reply = 'stubbed';
        Assert.areEqual('stubbed', target.shared());
    }

    private static Boolean rejected(Type target) {
        try {
            Test.createStub(target, new CoverageStubRecorder());
        } catch (TypeException ex) {
            return true;
        }
        return false;
    }

    @IsTest
    static void rejectsUnsupportedTypes() {
        Assert.isTrue(rejected(CoverageStubLocked.class));
        Assert.isTrue(rejected(CoverageBatch.class));
        Assert.isTrue(rejected(Account.class));
        Assert.isTrue(rejected(InnerStubTarget.class));
    }
}
