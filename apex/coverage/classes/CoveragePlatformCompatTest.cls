@IsTest
private class CoveragePlatformCompatTest {
    private static HttpRequest request() {
        HttpRequest req = new HttpRequest();
        req.setEndpoint('https://example.com/platform');
        req.setMethod('GET');
        return req;
    }

    private static String log() {
        return String.join(CoveragePlatformSupport.received, ',');
    }

    @IsTest
    static void roundingModes() {
        Decimal up = 2.1;
        Decimal down = -2.1;
        Assert.areEqual(3, up.setScale(0, RoundingMode.UP));
        Assert.areEqual(-3, down.setScale(0, RoundingMode.UP));
        Assert.areEqual(-2, down.setScale(0, RoundingMode.DOWN));
        Assert.areEqual(3, up.setScale(0, RoundingMode.CEILING));
        Assert.areEqual(-2, down.setScale(0, RoundingMode.CEILING));
        Assert.areEqual(2, up.setScale(0, RoundingMode.FLOOR));
        Assert.areEqual(-3, down.setScale(0, RoundingMode.FLOOR));
        Assert.areEqual(2, (2.5).setScale(0, RoundingMode.HALF_DOWN));
        Assert.areEqual(3, (2.5).setScale(0, RoundingMode.HALF_UP));
        Assert.areEqual(2, (2.5).setScale(0, RoundingMode.HALF_EVEN));
        Assert.areEqual(2, (2.0).setScale(0, RoundingMode.UNNECESSARY));
        Boolean thrown = false;
        try { up.setScale(0, RoundingMode.UNNECESSARY); } catch (MathException e) { thrown = true; }
        Assert.isTrue(thrown);
    }

    @IsTest
    static void scaleDivideAndParse() {
        Decimal d = 10;
        Assert.areEqual('10.00', String.valueOf(d.setScale(2)));
        Assert.areEqual('5.00', String.valueOf(d.divide(2, 2)));
        Assert.areEqual(3.34, d.divide(3, 2, RoundingMode.UP));
        Assert.areEqual(0.66, (2.0).divide(3, 2, RoundingMode.DOWN));
        Assert.areEqual('1000', Decimal.valueOf('1E+3').toPlainString());
        Assert.areEqual(2, Math.round(2.5));
        Assert.areEqual(4, Math.round(3.5));
        Assert.areEqual(2L, Math.roundToLong(2.5));
        Boolean thrown = false;
        try { Decimal.valueOf('abc'); } catch (TypeException e) { thrown = true; }
        Assert.isTrue(thrown);
    }

    @IsTest
    static void additionalLimits() {
        List<Account> rows = [SELECT Id, (SELECT Id FROM Contacts), (SELECT Id FROM Opportunities) FROM Account];
        Assert.areEqual(2, Limits.getAggregateQueries());
        Assert.areEqual(300, Limits.getLimitAggregateQueries());
        insert new Task(Subject = 'loc', Status = 'Completed');
        Database.QueryLocator loc = Database.getQueryLocator('SELECT Id FROM Task');
        Assert.areEqual(2, Limits.getQueries());
        Assert.areEqual(1, Limits.getQueryLocatorRows());
        Assert.isTrue(loc.iterator().hasNext());
        Assert.areEqual(2, Limits.getQueries());
        Savepoint sp = Database.setSavepoint();
        Database.rollback(sp);
        Assert.areEqual(3, Limits.getDmlStatements());
    }

    @IsTest
    static void limitsRestoreAfterStopTest() {
        List<Task> rows = [SELECT Id FROM Task];
        Test.startTest();
        Assert.areEqual(0, Limits.getQueries());
        rows = [SELECT Id FROM Task];
        rows = [SELECT Id FROM Task];
        Test.stopTest();
        Assert.areEqual(1, Limits.getQueries());
        Assert.areEqual(100, Limits.getLimitQueries());
    }

    @IsTest
    static void asyncLimits() {
        List<Task> rows = [SELECT Id FROM Task];
        Test.startTest();
        System.enqueueJob(new CoveragePlatformSupport.Job());
        rows = [SELECT Id FROM Task];
        Test.stopTest();
        Assert.areEqual(200, CoveragePlatformSupport.asyncQueries);
        Assert.areEqual(60000, CoveragePlatformSupport.asyncCpu);
        Assert.areEqual(0, CoveragePlatformSupport.asyncUsed);
        Assert.areEqual(100, Limits.getLimitQueries());
    }

    @IsTest
    static void futureLimits() {
        Test.startTest();
        CoveragePlatformSupport.later();
        Test.stopTest();
        Assert.areEqual(200, CoveragePlatformSupport.asyncQueries);
    }

    @IsTest
    static void orgLimits() {
        Map<String, System.OrgLimit> m = OrgLimits.getMap();
        System.OrgLimit o = m.get('DailyApiRequests');
        Assert.areEqual('DailyApiRequests', o.getName());
        Assert.isTrue(o.getLimit() > 0);
        Assert.areEqual(0, o.getValue());
        Assert.areEqual(m.size(), OrgLimits.getAll().size());
    }

    @IsTest
    static void eventsDeliverInOrder() {
        CoveragePlatformSupport.received.clear();
        CoveragePlatformSupport.errors.clear();
        List<Database.SaveResult> results = EventBus.publish(new List<CoverageSignal__e>{
            new CoverageSignal__e(Message__c = 'a'), new CoverageSignal__e(Message__c = 'b')
        });
        Assert.isTrue(results[1].isSuccess());
        Assert.areEqual(1, Limits.getPublishImmediateDML());
        Assert.areEqual(0, Limits.getDmlStatements());
        Assert.areEqual('', log());
        CoveragePlatformSupport.publisher = UserInfo.getUserId();
        Test.getEventBus().deliver();
        Assert.areEqual('a,b', log());
        Assert.areEqual(CoveragePlatformSupport.publisher, UserInfo.getUserId());
    }

    @IsTest
    static void eventValidationAndUuid() {
        CoveragePlatformSupport.received.clear();
        CoveragePlatformSupport.errors.clear();
        Database.SaveResult bad = EventBus.publish(new CoverageSignal__e(Message__c = 'x'.repeat(100)));
        Assert.isFalse(bad.isSuccess());
        CoverageSignal__e e = (CoverageSignal__e) CoverageSignal__e.SObjectType.newSObject(null, true);
        Assert.isNotNull(e.EventUuid);
    }

    @IsTest
    static void publishBehavior() {
        CoveragePlatformSupport.received.clear();
        CoveragePlatformSupport.errors.clear();
        Savepoint sp = Database.setSavepoint();
        EventBus.publish(new CoverageCommit__e(Message__c = 'lost'));
        EventBus.publish(new CoverageSignal__e(Message__c = 'kept'));
        Assert.areEqual(2, Limits.getDmlStatements());
        Database.rollback(sp);
        Test.startTest();
        EventBus.publish(new CoverageCommit__e(Message__c = 'ok'));
        Test.stopTest();
        Assert.areEqual('commit:lost,commit:ok,kept', log());
    }

    @IsTest
    static void eventRetries() {
        CoveragePlatformSupport.received.clear();
        CoveragePlatformSupport.errors.clear();
        EventBus.publish(new CoverageSignal__e(Message__c = 'retry'));
        Test.getEventBus().deliver();
        Test.getEventBus().deliver();
        Test.getEventBus().deliver();
        Assert.areEqual('retry0,retry1,retry2', log());
        Assert.areEqual('again', CoveragePlatformSupport.errors[0]);
        Assert.areEqual(1, [SELECT COUNT() FROM Task WHERE Subject = 'signal retry']);
    }

    @IsTest
    static void eventCheckpointAndChain() {
        CoveragePlatformSupport.received.clear();
        CoveragePlatformSupport.errors.clear();
        EventBus.publish(new List<CoverageSignal__e>{
            new CoverageSignal__e(Message__c = 'checkpoint'), new CoverageSignal__e(Message__c = 'chain')
        });
        Test.getEventBus().deliver();
        Assert.areEqual('checkpoint', log());
        Test.getEventBus().deliver();
        Assert.areEqual('checkpoint,chain', log());
        Test.getEventBus().deliver();
        Assert.areEqual('checkpoint,chain,commit:chained', log());
    }

    @IsTest
    static void restResource() {
        RestContext.request = new RestRequest();
        RestContext.response = new RestResponse();
        RestContext.request.addParameter('q', 'v');
        RestContext.request.addHeader('X-In', 'h');
        Assert.areEqual('v:h', CoveragePlatformRest.fetch());
        CoveragePlatformRest.create();
        Assert.areEqual(201, RestContext.response.statusCode);
        Assert.areEqual('yes', RestContext.response.headers.get('X-Out'));
    }

    @IsTest
    static void staticResourceMocks() {
        StaticResourceCalloutMock one = new StaticResourceCalloutMock();
        one.setStaticResource('CoverageAccounts');
        one.setStatusCode(202);
        one.setStatus('Accepted');
        one.setHeader('Content-Type', 'text/csv');
        Test.setMock(HttpCalloutMock.class, one);
        HttpResponse res = new Http().send(request());
        Assert.areEqual(202, res.getStatusCode());
        Assert.areEqual('Accepted', res.getStatus());
        Assert.areEqual('text/csv', res.getHeader('Content-Type'));
        Assert.isTrue(res.getBody().contains('Loaded'));

        MultiStaticResourceCalloutMock many = new MultiStaticResourceCalloutMock();
        many.setStaticResource('https://example.com/platform', 'CoverageAccounts');
        many.setStatusCode(200);
        Test.setMock(HttpCalloutMock.class, many);
        Assert.areEqual(res.getBody(), new Http().send(request()).getBody());

        one.setStaticResource('NoSuchResource');
        Test.setMock(HttpCalloutMock.class, one);
        String message;
        try { new Http().send(request()); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Static Resource not found: NoSuchResource', message);
    }

    @IsTest
    static void calloutAfterDml() {
        HttpRequest req = request();
        req.setCompressed(true);
        Assert.isTrue(req.getCompressed());
        Test.setMock(HttpCalloutMock.class, new CoverageCalloutMock());
        insert new Task(Subject = 'pending', Status = 'Completed');
        Boolean thrown = false;
        try { new Http().send(req); } catch (CalloutException e) { thrown = true; }
        Assert.isTrue(thrown);
        Test.startTest();
        Assert.areEqual(200, new Http().send(req).getStatusCode());
        Test.stopTest();
    }
}
