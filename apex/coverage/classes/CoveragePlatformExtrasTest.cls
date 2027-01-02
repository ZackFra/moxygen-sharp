@IsTest
private class CoveragePlatformExtrasTest {
    static Id finishedJob;
    static ParentJobResult outcome;
    static String failure;
    static Quiddity seen;
    static String jobRequest;
    static List<String> succeeded = new List<String>();
    static List<String> failed = new List<String>();

    public class Echo implements Callable {
        public Object call(String action, Map<String, Object> args) {
            return action + ':' + args.get('value');
        }
    }

    public class Job implements Queueable, Finalizer, Database.AllowsCallouts {
        Boolean explode;
        public Job(Boolean explode) { this.explode = explode; }
        public void execute(QueueableContext context) {
            System.attachFinalizer(this);
            seen = Request.getCurrent().getQuiddity();
            jobRequest = Request.getCurrent().getRequestId();
            if (explode) throw new IllegalArgumentException('boom');
        }
        public void execute(FinalizerContext context) {
            finishedJob = context.getAsyncApexJobId();
            outcome = context.getResult();
            failure = context.getException() == null ? null : context.getException().getMessage();
            Assert.areEqual(jobRequest, context.getRequestId(), 'same request');
        }
    }

    public class FailingBatch implements Database.Batchable<SObject>, Database.RaisesPlatformEvents {
        public Database.QueryLocator start(Database.BatchableContext context) {
            return Database.getQueryLocator('SELECT Id FROM Account');
        }
        public void execute(Database.BatchableContext context, List<SObject> scope) {
            throw new IllegalArgumentException('batch boom');
        }
        public void finish(Database.BatchableContext context) {}
    }

    public class Callback implements EventBus.EventPublishSuccessCallback, EventBus.EventPublishFailureCallback {
        public void onSuccess(EventBus.SuccessResult result) { succeeded.addAll(result.getEventUuids()); }
        public void onFailure(EventBus.FailureResult result) { failed.addAll(result.getEventUuids()); }
    }

    public class Choices extends VisualEditor.DynamicPicklist {
        public override VisualEditor.DataRow getDefaultValue() { return new VisualEditor.DataRow('B', 'b'); }
        public override VisualEditor.DynamicPickListRows getValues() {
            VisualEditor.DynamicPickListRows rows = new VisualEditor.DynamicPickListRows();
            rows.addRow(new VisualEditor.DataRow('B', 'b'));
            rows.addRow(new VisualEditor.DataRow('A', 'a'));
            return rows;
        }
    }

    public class Loader implements Cache.CacheBuilder {
        public Object doLoad(String key) { return 'loaded ' + key; }
    }

    @IsTest
    static void fieldSetsFromMetadata() {
        Schema.FieldSet summary = Schema.SObjectType.Invoice__c.fieldSets.getMap().get('summary');
        Assert.areEqual('Summary', summary.getName(), 'name');
        Assert.areEqual('Invoice Summary', summary.getLabel(), 'label');
        Assert.areEqual('Invoice summary', summary.getDescription(), 'description');
        Assert.isNull(summary.getNameSpace(), 'namespace');
        Assert.areEqual(Invoice__c.SObjectType, summary.getSObjectType(), 'owner');
        List<Schema.FieldSetMember> members = summary.getFields();
        Assert.areEqual(3, members.size(), 'only displayed fields');
        Assert.isTrue(members[0].getRequired(), 'required');
        Schema.FieldSetMember amount = members[1];
        Assert.areEqual('Amount__c', amount.getFieldPath(), 'path');
        Assert.areEqual('Amount', amount.getLabel(), 'member label');
        Assert.areEqual(Invoice__c.Amount__c.getDescribe().getType(), amount.getType(), 'type');
        Assert.isFalse(amount.getDBRequired(), 'db required');
        Assert.areEqual('Amount__c', amount.getSObjectField().getDescribe().getName(), 'token');
        Assert.areEqual(Schema.DisplayType.PICKLIST, members[2].getType(), 'related field type');
        Assert.areEqual('Summary', Schema.SObjectType.Invoice__c.fieldSets.Summary.getName(), 'named access');
        Assert.areEqual(1, Account.SObjectType.getDescribe().fieldSets.getMap().size(), 'standard object');
        Assert.areEqual(0, Lead.SObjectType.getDescribe().fieldSets.getMap().size(), 'none');
    }

    @IsTest
    static void callableAndType() {
        Type t = Type.forName('', 'CoveragePlatformExtrasTest.Echo');
        Assert.isTrue(Callable.class.isAssignableFrom(t), 'assignable');
        Callable echo = (Callable) t.newInstance();
        Assert.areEqual('say:hi', echo.call('say', new Map<String, Object>{ 'value' => 'hi' }), 'call');
    }

    @IsTest
    static void finalizerRunsAfterSuccess() {
        Assert.areEqual(Quiddity.RUNTEST_SYNC, Request.getCurrent().getQuiddity(), 'test quiddity');
        String outer = Request.getCurrent().getRequestId();
        Test.startTest();
        Id jobId = System.enqueueJob(new Job(false));
        Test.stopTest();
        Assert.areEqual(jobId, finishedJob, 'job id');
        Assert.areEqual(ParentJobResult.SUCCESS, outcome, 'success');
        Assert.areEqual(Quiddity.RUNTEST_ASYNC, seen, 'queueable quiddity');
        Assert.areNotEqual(outer, jobRequest, 'new request');
        Assert.areEqual(outer, Request.getCurrent().getRequestId(), 'restored');
        Assert.areEqual(Quiddity.RUNTEST_DEPLOY, Quiddity.valueOf('RUNTEST_DEPLOY'), 'quiddity value');
    }

    @IsTest
    static void finalizerSeesFailure() {
        try {
            Test.startTest();
            System.enqueueJob(new Job(true));
            Test.stopTest();
        } catch (Exception e) {
            Assert.areEqual('boom', e.getMessage(), 'rethrown');
        }
        Assert.areEqual(System.ParentJobResult.UNHANDLED_EXCEPTION, outcome, 'failed');
        Assert.areEqual('boom', failure, 'failure message');
        Boolean rejected = false;
        try {
            System.attachFinalizer(new Job(false));
        } catch (HandledException e) {
            rejected = true;
        }
        Assert.isTrue(rejected, 'only inside queueables');
    }

    @IsTest
    static void batchErrorsPublishEvents() {
        insert new Account(Name = 'A');
        try {
            Test.startTest();
            Database.executeBatch(new FailingBatch());
            Test.stopTest();
        } catch (Exception e) {
            Assert.isNotNull(e, 'rethrown');
        }
        Test.getEventBus().deliver();
        Assert.areEqual('batch boom', CoveragePlatformSupport.batchError, 'message');
    }

    @IsTest
    static void eventCallbacks() {
        CoverageEvent__e ok = new CoverageEvent__e(Message__c = 'ok');
        System.EventBus.publishWithAccessLevel(new CoverageEvent__e(Message__c = 'plain'), AccessLevel.SYSTEM_MODE);
        System.EventBus.publish(ok, new Callback());
        Assert.isNotNull(ok.EventUuid, 'uuid');
        Test.getEventBus().deliver();
        Assert.areEqual(ok.EventUuid, succeeded[0], 'success callback');
        CoverageEvent__e bad = new CoverageEvent__e(Message__c = 'bad');
        EventBus.publish(bad, new Callback());
        Test.getEventBus().fail();
        Assert.areEqual(bad.EventUuid, failed[0], 'failure callback');
    }

    @IsTest
    static void dynamicPicklist() {
        VisualEditor.DynamicPicklist choices = new Choices();
        Assert.areEqual('b', choices.getDefaultValue().getValue(), 'default');
        VisualEditor.DynamicPickListRows rows = choices.getValues();
        rows.sort();
        Assert.areEqual(2, rows.size(), 'size');
        Assert.areEqual('A', rows.get(0).getLabel(), 'sorted');
        Assert.isTrue(choices.isValid('a'), 'valid');
    }

    @IsTest
    static void invocableFlowAndApex() {
        Invocable.Action flowAction = Invocable.Action.createCustomAction('flow', 'Cov_Basics');
        flowAction.setInvocations(new List<Map<String, Object>>{ new Map<String, Object>{ 'who' => 'Ann', 'amount' => 200 } });
        Invocable.Action.Result result = flowAction.invoke()[0];
        Assert.isTrue(result.isSuccess(), 'flow ran');
        Assert.areEqual('Hello!', result.getOutputParameters().get('greeting'), 'flow output');
        Assert.areEqual('Cov_Basics', result.getAction().getName(), 'action');

        Invocable.Action simple = Invocable.Action.createCustomAction('apex', 'CovFlowSimpleAction');
        simple.setInvocationParameter('input', 'abc');
        simple.addInvocation().setInvocationParameter('input', 'abcd');
        List<Invocable.Action.Result> lengths = simple.invoke();
        Assert.areEqual(4, lengths[1].getOutputParameters().get('output'), 'simple output');

        Invocable.Action complex = Invocable.Action.createCustomAction('apex', 'CovFlowAction');
        complex.setInvocationParameter('word', 'ab').setInvocationParameter('times', 2);
        Assert.areEqual('abab', complex.invoke()[0].getOutputParameters().get('repeated'), 'complex output');

        Invocable.Action.Result missing = Invocable.Action.createCustomAction('flow', 'Nope').invoke()[0];
        Assert.isFalse(missing.isSuccess(), 'missing flow');
        Assert.areEqual('MISSING_RECORD', missing.getErrors()[0].getCode(), 'error code');
    }

    @IsTest
    static void invocableResultFromJson() {
        String body = '{"success":false,"errors":[{"code":"X","message":"bad"}],"outputParameters":{}}';
        Invocable.Action.Result result = (Invocable.Action.Result) JSON.deserialize(body, Invocable.Action.Result.class);
        result.getOutputParameters().put('k', 'v');
        Assert.isFalse(result.isSuccess(), 'deserialized');
        Assert.areEqual('bad', result.getErrors()[0].getMessage(), 'error');
        Assert.areEqual('v', result.getOutputParameters().get('k'), 'output');
    }

    @IsTest
    static void cachePartitionsAndExceptions() {
        Cache.OrgPartition part = Cache.Org.getPartition('local.Coverage');
        Assert.areEqual('loaded k', part.get(Loader.class, 'k'), 'builder');
        Assert.areEqual(1, part.getNumKeys(), 'keys');
        Assert.isTrue(part.remove(Loader.class, 'k'), 'removed');
        Cache.Partition session = Cache.Session.getPartition('local.Coverage');
        Assert.isTrue(session.isAvailable(), 'available');
        session.put('a', 1, 300);
        Assert.isTrue(session.getKeys().contains('a'), 'session key');
        Assert.isTrue(session.remove('a'), 'session remove');
        try {
            throw new AuraHandledException('nope');
        } catch (AuraHandledException e) {
            Assert.areEqual('Script-thrown exception', e.getMessage(), 'aura');
            e.setMessage('shown');
            Assert.areEqual('shown', e.getMessage(), 'aura setMessage');
        }
        Assert.areEqual('NONE', LoggingLevel.NONE.name(), 'logging level');
    }
}
