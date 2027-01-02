@IsTest
private class CoverageWide15CTest {
    @future
    static void later() { Wide15CSupport.seen.add('U' + Limits.getLimitCallouts() + Wide15CSupport.call()); }

    @future(callout=true)
    static void laterCalling() { Wide15CSupport.seen.add('C' + Wide15CSupport.call()); }

    virtual class Job implements Queueable {
        public void execute(QueueableContext context) { Wide15CSupport.seen.add('Q' + Limits.getLimitCallouts() + Wide15CSupport.call()); }
    }
    class CallingJob extends Job implements Database.AllowsCallouts {}

    class Work implements Database.Batchable<Integer> {
        public Iterable<Integer> start(Database.BatchableContext context) { Wide15CSupport.seen.add('B' + Limits.getLimitCallouts()); return new List<Integer>{ 1 }; }
        public void execute(Database.BatchableContext context, List<Integer> scope) {}
        public void finish(Database.BatchableContext context) {}
    }

    class Nightly implements Schedulable {
        public void execute(SchedulableContext context) { Wide15CSupport.seen.add('T'); }
    }


    @IsTest
    static void jobsRunByKindWithTheirCalloutRules() {
        Wide15CSupport.reset('');
        Test.setMock(HttpCalloutMock.class, new Wide15CSupport());
        System.schedule('w15', '0 0 1 * * ?', new Nightly());
        Database.executeBatch(new Work());
        System.enqueueJob(new Job());
        later();
        Test.startTest();
        System.enqueueJob(new CallingJob());
        laterCalling();
        Test.stopTest();
        Assert.areEqual('U100refused|Cok|Q0refused|Q100ok|B0|T', Wide15CSupport.log());
    }

    @IsTest
    static void overflowBatchesWaitInTheFlexQueue() {
        List<Id> ids = new List<Id>();
        Test.startTest();
        for (Integer i = 0; i < 7; i++) ids.add(Database.executeBatch(new Work()));
        Assert.areEqual(5, [SELECT COUNT() FROM AsyncApexJob WHERE Status = 'Queued']);
        Assert.areEqual(2, [SELECT COUNT() FROM AsyncApexJob WHERE Status = 'Holding']);
        Assert.areEqual(ids[5], Test.getFlexQueueOrder()[0]);
        Assert.isFalse(FlexQueue.moveJobToFront(ids[5]));
        Assert.isTrue(FlexQueue.moveJobToFront(ids[6]));
        String message;
        try { FlexQueue.moveJobToFront(ids[0]); } catch (NoSuchElementException e) { message = e.getMessage(); }
        Assert.areEqual('Job with id ' + ids[0] + ' not found in the queue', message);
        System.abortJob(ids[6]);
        Assert.areEqual(1, Test.getFlexQueueOrder().size());
        Test.stopTest();
        Assert.areEqual(0, Test.getFlexQueueOrder().size());
    }

    @IsTest
    static void mocksAreChecked() {
        List<String> errors = new List<String>();
        try { Test.setMock(Wide15CSupport.class, new Wide15CSupport()); } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Test.setMock(HttpCalloutMock.class, new Job()); } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Test.setMock(null, new Job()); } catch (NullPointerException e) { errors.add(e.getMessage()); }
        Test.setMock(HttpCalloutMock.class, new Wide15CSupport());
        try { new Http().send(null); } catch (NullPointerException e) { errors.add(e.getMessage()); }
        MultiStaticResourceCalloutMock many = new MultiStaticResourceCalloutMock();
        many.setStaticResource('https://other.example.com', 'CoverageAccounts');
        Test.setMock(HttpCalloutMock.class, many);
        try { Wide15CSupport.call(); } catch (NullPointerException e) { errors.add(e.getMessage()); }
        Test.setMock(HttpCalloutMock.class, null);
        try { Wide15CSupport.call(); } catch (TypeException e) { errors.add(e.getMessage()); }
        Assert.areEqual('Supplied type is not an interface|Mock object doesn\'t implement the supplied interface|Null type token|Argument 1 cannot be null|Static Resource not found: <null>|Methods defined as TestMethod do not support Web service callouts', String.join(errors, '|'));
    }

    @IsTest
    static void soapCallsCountAsCallouts() {
        String missing;
        try { Wide15CSupport.soap(); } catch (TypeException e) { missing = e.getMessage(); }
        Assert.areEqual('Methods defined as TestMethod do not support Web service callouts', missing);
        Test.setMock(WebServiceMock.class, new Wide15CSupport());
        Assert.areEqual('soap', Wide15CSupport.soap());
        Assert.areEqual(1, Limits.getCallouts());
        insert new Account(Name = 'pending');
        String pending;
        try { Wide15CSupport.soap(); } catch (CalloutException e) { pending = e.getMessage(); }
        Assert.isTrue(pending.startsWith('You have uncommitted work pending'));
    }

    @IsTest
    static void continuationMethodsAreInvoked() {
        Wide15CSupport.reset('');
        Continuation chain = new Continuation(30);
        Wide15CSupport controller = new Wide15CSupport();
        chain.addHttpRequest(new HttpRequest());
        chain.getRequests().clear();
        Assert.areEqual(1, chain.getRequests().size());
        List<String> errors = new List<String>();
        try { Test.invokeContinuationMethod(controller, chain); } catch (NullPointerException e) { errors.add(e.getMessage()); }
        chain.continuationMethod = 'absent';
        try { Test.invokeContinuationMethod(controller, chain); } catch (TypeException e) { errors.add(e.getMessage()); }
        Assert.areEqual('Continuation.ContinuationMethod is null|No method \'absent()\' on provided controller type.', String.join(errors, '|'));
        chain.continuationMethod = 'finish';
        Assert.areEqual('finished', Test.invokeContinuationMethod(controller, chain));
        chain.continuationMethod = 'quiet';
        Assert.isNull(Test.invokeContinuationMethod(controller, chain));
        Assert.areEqual('quiet', Wide15CSupport.log());
    }

    @IsTest
    static void interfaceStubsFollowThePlatform() {
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        Wide15CContract stub = (Wide15CContract) Test.createStub(Wide15CContract.class, recorder);
        recorder.reply = 3;
        Assert.areEqual(3, stub.count('a'));
        Assert.areEqual('unnamed__0', recorder.paramNames[0]);
        recorder.reply = new List<Object>();
        stub.items();
        Assert.areEqual('List<ANY>', recorder.returnType.getName());
        List<String> errors = new List<String>();
        try { stub.names(); } catch (TypeException e) { errors.add(e.getMessage()); }
        recorder.reply = 5L;
        try { stub.count('a'); } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Test.createStub(Queueable.class, recorder); } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Test.createStub(Wide15CContract.class, null); } catch (NullPointerException e) { errors.add(e.getMessage()); }
        Assert.areEqual('Invalid conversion from runtime type List<ANY> to List<String>|Invalid conversion from runtime type Long to Integer|Test.createStub() can only be called with classes in the current namespace|stubProvider cannot be null', String.join(errors, '|'));
        Assert.isTrue(String.valueOf(stub).startsWith('Wide15CContract__sfdc_ApexStub:[stubProvider='));
    }

    @IsTest
    static void publishingReportsIdsAndErrors() {
        Wide15CSupport.reset('map');
        Wide15C__e event = new Wide15C__e(Message__c = 'a');
        Database.SaveResult result = EventBus.publish(event);
        Assert.isNotNull(result.getId());
        Assert.areEqual(event.EventUuid, EventBus.getOperationId(result));
        Database.SaveResult bad = EventBus.publish(new Wide15C__e(Message__c = 'x'.repeat(90)));
        Assert.areEqual('Value too long for field', bad.getErrors()[0].getMessage());
        Assert.isNull(EventBus.getOperationId(bad));
        String message;
        try { event.put('EventUuid', 'mine'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('Field EventUuid is not editable', message);
        try { EventBus.publish((Wide15C__e) null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Attempt to de-reference a null object', message);
        Database.SaveResult tracked = EventBus.publish(new Wide15C__e(Message__c = 'b'), new Wide15CSupport());
        Assert.areEqual(StatusCode.OPERATION_WITH_CALLBACK_ENQUEUED, tracked.getErrors()[0].getStatusCode());
        Test.getEventBus().deliver();
        Assert.areEqual('AutomatedProcess|ab0|2', Wide15CSupport.log());
        try { EventBus.TriggerContext.currentContext().setResumeCheckpoint('9'); }
        catch (EventBus.InvalidReplayIdException e) { message = e.getTypeName() + ':' + e.getMessage(); }
        Assert.areEqual('eventbus.InvalidReplayIdException:9', message);
    }

    @IsTest
    static void retriesAbsorbNewEvents() {
        Wide15CSupport.reset('retry');
        Wide15CSupport.publish('a');
        Test.getEventBus().deliver();
        Wide15CSupport.publish('b');
        Test.getEventBus().deliver();
        Wide15CSupport.publish('c');
        Test.getEventBus().deliver();
        Assert.areEqual('a0|ab1:again|c1:again', Wide15CSupport.log());
    }

    @IsTest
    static void checkpointsWinOverRetries() {
        Wide15CSupport.reset('resume');
        Wide15CSupport.publish('a,b');
        Test.getEventBus().deliver();
        Test.getEventBus().deliver();
        Wide15CSupport.publish('c');
        Test.getEventBus().fail();
        Test.getEventBus().deliver();
        Assert.areEqual('ab0|b0', Wide15CSupport.log());
    }

    @IsTest
    static void stopTestDeliversOneRound() {
        Wide15CSupport.reset('chain');
        Test.startTest();
        Wide15CSupport.publish('a');
        Test.stopTest();
        Assert.areEqual('a0', Wide15CSupport.log());
        Test.getEventBus().deliver();
        Assert.areEqual('a0|z0', Wide15CSupport.log());
    }
}
