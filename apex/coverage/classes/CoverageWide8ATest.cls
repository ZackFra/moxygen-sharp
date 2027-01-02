@IsTest
private class CoverageWide8ATest {
    enum Mode { INSERT_MODE, UPDATE_MODE }
    class Holder { Mode mode; }

    @IsTest
    static void listPublishWithAccessLevelCountsAsDml() {
        EventBus.publishWithAccessLevel(new CoverageEvent__e(Message__c = 'a'), AccessLevel.SYSTEM_MODE);
        Assert.areEqual(0, Limits.getDmlStatements());
        Assert.areEqual(1, Limits.getPublishImmediateDML());
        EventBus.publishWithAccessLevel(new List<SObject>{ new CoverageEvent__e(Message__c = 'a'), new CoverageEvent__e(Message__c = 'b') }, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(1, Limits.getDmlStatements());
        Assert.areEqual(2, Limits.getDmlRows());
        Assert.areEqual(1, Limits.getPublishImmediateDML());
        EventBus.publishWithAccessLevel(new List<SObject>(), AccessLevel.SYSTEM_MODE);
        Assert.areEqual(1, Limits.getDmlStatements());
    }

    @IsTest
    static void orchestrationEventNeedsInstance() {
        Database.SaveResult r = EventBus.publish(new FlowOrchestrationEvent());
        Assert.isFalse(r.isSuccess());
        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, r.getErrors()[0].getStatusCode());
        Assert.areEqual(1, Limits.getPublishImmediateDML());
    }

    @IsTest
    static void createInterviewErrors() {
        String message;
        try { Flow.Interview.createInterview(null, new Map<String, Object>()); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument flowName cannot be null', message);
        try { Flow.Interview.createInterview('Nope_X', new Map<String, Object>()); } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid type: Nope_X', message);
        try { Flow.Interview.createInterview('ns', 'Nope_X', new Map<String, Object>()); } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid type: ns.Nope_X', message);
    }

    @IsTest
    static void afterSaveFlowsRunInBulk() {
        List<FlowItem__c> items = new List<FlowItem__c>();
        for (Integer i = 0; i < 3; i++) items.add(new FlowItem__c(Name = 'n' + i, Kind__c = 'w8bulk'));
        insert items;
        Assert.areEqual(1, CovW8Action.calls);
        Assert.areEqual(3, Limits.getDmlStatements());
        for (FlowItem__c item : [SELECT Name, Trace__c FROM FlowItem__c]) Assert.areEqual(item.Name + ':3', item.Trace__c);
        List<FlowLog__c> logs = [SELECT Name, Message__c FROM FlowLog__c];
        Assert.areEqual(3, logs.size());
        for (FlowLog__c log : logs) Assert.areEqual(log.Message__c + ':3', log.Name);
    }

    @IsTest
    static void bulkFlowFailureIsReported() {
        List<FlowItem__c> items = new List<FlowItem__c>{ new FlowItem__c(Name = 'a', Kind__c = 'fault'), new FlowItem__c(Name = 'b', Kind__c = 'fault') };
        Boolean failed = false;
        try { insert items; } catch (DmlException e) { failed = e.getMessage().contains('CANNOT_EXECUTE_FLOW_TRIGGER'); }
        Assert.isTrue(failed);
    }

    @IsTest
    static void waitPausesUntilEvent() {
        Flow.Interview skip = Flow.Interview.createInterview('Cov_W8Wait', new Map<String, Object>{ 'gate' => 'no' });
        skip.start();
        Assert.areEqual('skipped', skip.getVariableValue('o'));
        Flow.Interview paused = Flow.Interview.createInterview('Cov_W8Wait', new Map<String, Object>{ 'gate' => 'go' });
        paused.start();
        Assert.isNull(paused.getVariableValue('o'));
        EventBus.publish(new CoverageCommit__e(Message__c = 'hello'));
        Test.getEventBus().deliver();
        Assert.areEqual('hello', [SELECT Message__c FROM FlowLog__c WHERE Name = 'w8resumed'].Message__c);
    }

    @IsTest
    static void collectionProcessors() {
        Flow.Interview i = Flow.Interview.createInterview('Cov_W8Coll', new Map<String, Object>{ 'items' => new List<Decimal>{ 2, 1, 3 } });
        i.start();
        List<Decimal> kept = (List<Decimal>) i.getVariableValue('kept');
        List<Decimal> top = (List<Decimal>) i.getVariableValue('items');
        Assert.areEqual(2, kept.size());
        Assert.areEqual(2, kept[0]);
        Assert.areEqual(2, top.size());
        Assert.areEqual(3, top[0]);
    }

    @IsTest
    static void orchestrationBackgroundStep() {
        Flow.Interview i = Flow.Interview.createInterview('Cov_W8Orch', new Map<String, Object>{ 'word' => 'x', 'who' => UserInfo.getUserName() });
        i.start();
        Assert.areEqual('step x', i.getVariableValue('res'));
    }

    @IsTest
    static void safeEnumNameChain() {
        Holder h = new Holder();
        Assert.isFalse(h.mode?.name().contains('UPDATE') == true);
        h.mode = Mode.UPDATE_MODE;
        Assert.isTrue(h.mode?.name().toLowerCase().contains('update') == true);
    }

    @IsTest
    static void deletingPhoneClearsAddressLookup() {
        Account a = new Account(Name = 'a');
        insert a;
        ContactPointPhone p = new ContactPointPhone(TelephoneNumber = '1', ParentId = a.Id);
        insert p;
        insert new ContactPointAddress(Name = 'c', ContactPointPhoneId = p.Id);
        delete p;
        Assert.isNull([SELECT ContactPointPhoneId FROM ContactPointAddress].ContactPointPhoneId);
    }

    @IsTest
    static void savedIdsAvoidFakeIds() {
        Account a = new Account(Name = 'a');
        insert a;
        Assert.areNotEqual(Id.valueOf('001000000000001'), a.Id);
        upsert new List<Account>{ a, new Account(Name = 'b') };
        Assert.areEqual(2, [SELECT COUNT() FROM Account]);
    }

    @IsTest
    static void processBuilderRuns() {
        FlowItem__c item = new FlowItem__c(Name = 'p', Kind__c = 'w8process');
        insert item;
        item = [SELECT Amount__c, Prior__c FROM FlowItem__c];
        Assert.areEqual(4, item.Amount__c);
        Assert.areEqual(8, item.Prior__c);
    }

    @IsTest
    static void collectionHashUsesRecordContents() {
        List<Account> a = new List<Account>{ new Account(Name = 'a') };
        List<Account> b = new List<Account>{ new Account(Name = 'b') };
        Assert.areNotEqual(a.hashCode(), b.hashCode());
        Assert.areEqual(a.hashCode(), new List<Account>{ new Account(Name = 'a') }.hashCode());
        Assert.areNotEqual(new Map<String, SObject>{ 'k' => a[0] }.hashCode(), new Map<String, SObject>{ 'k' => b[0] }.hashCode());
    }
}
