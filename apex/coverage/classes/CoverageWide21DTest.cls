@IsTest
private class CoverageWide21DTest {
    static List<String> seen = new List<String>();

    static String counters() {
        return Limits.getQueueableJobs() + '/' + Limits.getAsyncCalls() + '/' + Limits.getFutureCalls();
    }

    static String ceilings() {
        return Limits.getLimitAsyncCalls() + '/' + Limits.getLimitHeapSize();
    }

    class Job implements Queueable, Finalizer {
        Boolean withFinal;
        Job(Boolean withFinal) { this.withFinal = withFinal; }
        public void execute(QueueableContext c) {
            seen.add('job ' + ceilings());
            if (withFinal) System.attachFinalizer(this);
        }
        public void execute(FinalizerContext c) {
            System.enqueueJob(new Job(false));
            seen.add('final ' + ceilings() + ' ' + counters());
        }
    }

    class Rows implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext c) {
            seen.add('start ' + ceilings());
            return Database.getQueryLocator('SELECT Id FROM Account ORDER BY Name');
        }
        public void execute(Database.BatchableContext c, List<SObject> scope) {
            AsyncApexJob child = [SELECT LastProcessed, LastProcessedOffset FROM AsyncApexJob WHERE Id = :c.getChildJobId()];
            seen.add('exec ' + child.LastProcessed + '/' + child.LastProcessedOffset);
        }
        public void finish(Database.BatchableContext c) { seen.add('finish'); }
    }

    class Nightly implements Schedulable {
        public void execute(SchedulableContext c) { seen.add('nightly'); }
    }

    @future
    static void later() { seen.add('later ' + ceilings()); }

    static String scheduleError(String name, String cron) {
        try { System.schedule(name, cron, new Nightly()); return 'ok'; } catch (Exception e) { return e.getMessage(); }
    }

    static String depthError(Integer depth) {
        AsyncOptions o = new AsyncOptions();
        o.MaximumQueueableStackDepth = depth;
        try { System.enqueueJob(new Job(false), o); return 'ok'; } catch (Exception e) { return e.getMessage(); }
    }

    static String signatureError(String value) {
        try { QueueableDuplicateSignature.Builder().addString(value).build(); return 'ok'; } catch (Exception e) { return e.getMessage(); }
    }

    static List<Account> accounts(Integer n) {
        List<Account> rows = new List<Account>();
        for (Integer i = 0; i < n; i++) rows.add(new Account(Name = 'a' + i));
        insert rows;
        return rows;
    }

    @IsTest
    static void asyncCallsCountEveryKind() {
        seen.clear();
        accounts(2);
        Test.startTest();
        System.enqueueJob(new Job(true));
        Assert.areEqual('1/1/0', counters());
        later();
        Assert.areEqual('1/2/1', counters());
        Database.executeBatch(new Rows());
        Assert.areEqual('1/3/1', counters());
        System.schedule('w21', '0 0 12 * * ?', new Nightly());
        Assert.areEqual('1/4/1', counters());
        System.scheduleBatch(new Rows(), 'w21b', 5);
        Assert.areEqual('1/5/1', counters());
        Test.stopTest();
        Assert.isTrue(seen.contains('job 51/25000000'), String.valueOf(seen));
        Assert.isTrue(seen.contains('final 1/25000000 1/1/0'), String.valueOf(seen));
        Assert.isTrue(seen.contains('later 51/25000000'), String.valueOf(seen));
        Assert.isTrue(seen.contains('start 1/25000000'), String.valueOf(seen));
        Assert.isTrue(seen.contains('exec 000000000000000/-1'), String.valueOf(seen));
        AsyncApexJob worker = [SELECT LastProcessed, LastProcessedOffset FROM AsyncApexJob WHERE JobType = 'BatchApexWorker'];
        Assert.areEqual(2, worker.LastProcessedOffset);
        Assert.isTrue(worker.LastProcessed.startsWith('001'));
    }

    @IsTest
    static void asyncOptionsAreChecked() {
        Assert.areEqual('Maximum stack depth has been reached.', depthError(0));
        Assert.areEqual('System.InvalidParameterValueException: Stack depth must be greater than 0', depthError(-1));
        String message;
        AsyncOptions none;
        try { System.enqueueJob(new Job(false), none); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Argument 2 cannot be null', message);
        Assert.areEqual('Cannot add null to a deduplication signature', signatureError(null));
        Assert.areEqual('ok', signatureError('x'.repeat(32)));
        Assert.areEqual('Deduplication signature exceeds the maximum length of 32 bytes', signatureError('x'.repeat(33)));
        AsyncOptions o = new AsyncOptions();
        o.DuplicateSignature = QueueableDuplicateSignature.Builder().addString('k').build();
        System.abortJob(System.enqueueJob(new Job(false), o));
        try { System.enqueueJob(new Job(false), o); } catch (DuplicateMessageException e) { message = e.getMessage(); }
        Assert.areEqual('Attempt to enqueue job with duplicate queueable signature', message);
        Integer scope;
        try { Database.executeBatch(new Rows(), scope); } catch (Exception e) { message = e.getMessage(); }
        Assert.areEqual('batchSize must not be null', message);
    }

    @IsTest
    static void schedulesReportCronErrors() {
        Assert.areEqual('cron expression cannot be \'null\'', scheduleError('w21', null));
        Assert.areEqual('Unexpected end of expression.', scheduleError('w21', '0 0 12 * *'));
        Assert.areEqual('Illegal characters for this position: \'GAR\'', scheduleError('w21', 'garbage'));
        Assert.areEqual('Minute and Second values must be between 0 and 59', scheduleError('w21', '0 61 1 * * ?'));
        Assert.areEqual('Hour values must be between 0 and 23', scheduleError('w21', '0 0 25 * * ?'));
        Assert.areEqual('Day of month values must be between 1 and 31', scheduleError('w21', '0 0 12 32 * ?'));
        Assert.areEqual('Month values must be between 1 and 12', scheduleError('w21', '0 0 12 * 13 ?'));
        Assert.areEqual('Invalid Month value: \'FOO\'', scheduleError('w21', '0 0 12 * FOO ?'));
        Assert.areEqual('Day-of-Week values must be between 1 and 7', scheduleError('w21', '0 0 12 ? * 9'));
        Assert.areEqual('A numeric value between 1 and 5 must follow the \'#\' option', scheduleError('w21', '0 0 12 ? * 6#6'));
        Assert.isTrue(scheduleError('w21', '0 0 12 * * ? 2200').endsWith('will never fire.'));
        Assert.areEqual('ok', scheduleError('w21', '0 0 12 * * ? 2090 1'));
        Assert.areEqual('ok', scheduleError('W21', '0 0 12 * * ?'));
        Assert.areEqual('The Apex job named "w21" is already scheduled for execution.', scheduleError('w21', '0 0 12 * * ?'));
        String message;
        try { System.scheduleBatch(new Rows(), 'w21', 5); } catch (AsyncException e) { message = e.getMessage(); }
        Assert.areEqual('The Apex job named "w21" is already scheduled for execution.', message);
        Id delayed = System.scheduleBatch(new Rows(), 'w21b', 5);
        CronTrigger t = [SELECT CronExpression, TimeZoneSidKey, CreatedById, StartTime, NextFireTime FROM CronTrigger WHERE Id = :delayed];
        Assert.areEqual('SimpleTrigger', t.CronExpression);
        Assert.areEqual('GMT', t.TimeZoneSidKey);
        Assert.areEqual(UserInfo.getUserId(), t.CreatedById);
        Assert.areEqual(t.NextFireTime, t.StartTime);
    }

    @IsTest
    static void rollbackDropsQueuedJobs() {
        seen.clear();
        Test.startTest();
        Savepoint sp = Database.setSavepoint();
        System.enqueueJob(new Job(false));
        Database.executeBatch(new Rows());
        System.schedule('w21', '0 0 12 * * ?', new Nightly());
        System.scheduleBatch(new Rows(), 'w21b', 5);
        later();
        Database.rollback(sp);
        Assert.areEqual('1/5/1', counters());
        Assert.areEqual(0, [SELECT COUNT() FROM AsyncApexJob WHERE JobType != 'Future']);
        Assert.areEqual(0, [SELECT COUNT() FROM CronTrigger]);
        Id kept = System.enqueueJob(new Job(false));
        Savepoint second = Database.setSavepoint();
        Integer before = Limits.getDmlStatements();
        System.abortJob(kept);
        Assert.areEqual(before + 1, Limits.getDmlStatements());
        Assert.areEqual(1, Limits.getDmlRows());
        Database.rollback(second);
        Assert.areEqual('Queued', [SELECT Status FROM AsyncApexJob WHERE Id = :kept].Status);
        Test.stopTest();
        Assert.areEqual(2, seen.size(), String.valueOf(seen));
    }

    @IsTest
    static void locatorsAndCursorsCountRows() {
        List<Account> rows = accounts(5);
        insert new Contact(LastName = 'c', AccountId = rows[0].Id);
        Test.startTest();
        Database.QueryLocator q = Database.getQueryLocator([SELECT Id, (SELECT Id FROM Contacts) FROM Account]);
        Assert.areEqual(5, Limits.getQueryLocatorRows());
        Database.QueryLocatorIterator it = q.iterator();
        Assert.areEqual(0, Limits.getQueryRows());
        it.next();
        Assert.areEqual(5, Limits.getQueryRows());
        Assert.isFalse(q.iterator().hasNext());
        ApexPages.StandardSetController c = new ApexPages.StandardSetController(Database.getQueryLocator([SELECT Id FROM Account]));
        c.setPageSize(2);
        c.getRecords();
        c.getRecords();
        Assert.areEqual(7, Limits.getQueryRows());
        c.next();
        Assert.areEqual(9, Limits.getQueryRows());
        Integer queries = Limits.getQueries();
        Database.Cursor cur = Database.getCursor('SELECT Id FROM Account');
        Assert.areEqual(queries, Limits.getQueries());
        cur.fetch(0, 2);
        Assert.areEqual(queries + 1, Limits.getQueries());
        Assert.areEqual(11, Limits.getQueryRows());
        String message;
        try { Database.getCursor('SELECT Id, (SELECT Id FROM Contacts) FROM Account'); } catch (QueryException e) { message = e.getMessage(); }
        Assert.areEqual('Query contains aggregate relationships, these are not permitted in cursor queries', message);
        System.runAs(new User(Id = UserInfo.getUserId())) { Assert.areEqual(1, Limits.getRunAs()); }
        Savepoint a = Database.setSavepoint();
        Savepoint b = Database.setSavepoint();
        Database.rollback(a);
        try { Database.rollback(b); } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual(5, Limits.getDmlStatements());
        Assert.areEqual(5, Limits.getSavepoints());
        Test.stopTest();
    }

    @IsTest
    static void eventResultsAndErrors() {
        Database.SaveResult bad = EventBus.publish(new CoverageEvent__e(Message__c = 'x', Amount__c = 12345.678));
        Assert.areEqual('Invalid number', bad.getErrors()[0].getMessage());
        List<Database.SaveResult> mixed = EventBus.publish(new List<CoverageEvent__e>{
            new CoverageEvent__e(Message__c = 'x', Amount__c = 12345), new CoverageEvent__e(Message__c = 'y', Amount__c = 1.675) });
        Assert.isTrue(String.valueOf(mixed[1].getId()).endsWith('00001AAA'), String.valueOf(mixed[1].getId()));
        Test.getEventBus().deliver();
        Assert.areEqual('y:1.68', [SELECT Subject FROM Task].Subject);
        String message;
        try { Database.query('SELECT Message__c FROM CoverageEvent__e'); } catch (QueryException e) { message = e.getMessage(); }
        Assert.areEqual('entity type CoverageEvent__e does not support query', message);
        try { insert new BatchApexErrorEvent(); } catch (DmlException e) { message = e.getMessage(); }
        Assert.areEqual('Argument must be of internal sObject type. use insertAsync() or insertImmediate() instead', message);
        Assert.areEqual('1QQxx0000000001GAA', String.valueOf(EventBus.publish(new BatchApexErrorEvent()).getId()));
    }

    @IsTest
    static void profileLicenseIsKept() {
        Assert.areEqual('Salesforce Platform', [SELECT UserLicense.Name FROM Profile WHERE Name = 'Wide21D Platform'].UserLicense.Name);
        Profile chatter = [SELECT UserLicense.Name, UserLicense.LicenseDefinitionKey FROM Profile WHERE Name = 'Wide21D Chatter'];
        Assert.areEqual('Chatter Free', chatter.UserLicense.Name);
        Assert.areEqual('CSN_User', chatter.UserLicense.LicenseDefinitionKey);
    }

    @IsTest
    static void countOverHiddenSetupObject() {
        User u = new User(LastName = 'W21', Alias = 'w21', Email = 'w21@example.com', Username = 'w21d@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Minimum Access - Salesforce'].Id);
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        System.runAs(u) {
            String message;
            try { Integer n = [SELECT COUNT() FROM ApexClass WHERE Id = null WITH USER_MODE]; } catch (QueryException e) { message = e.getMessage(); }
            Assert.isTrue(message.startsWith('No such column \'Id\' on entity \'ApexClass\'.'), message);
            try { Integer n = [SELECT COUNT() FROM PermissionSet WITH USER_MODE]; } catch (SecurityException e) { message = e.getMessage(); }
            Assert.areEqual('Access to entity \'PermissionSet\' denied', message);
        }
    }

    @IsTest
    static void objectLevelDependencies() {
        Database.SaveResult s = Database.insert(new PermissionSet(Name = 'W21a', Label = 'W21a', PermissionsTransferAnyLead = true), false);
        Assert.areEqual('Permission Transfer Leads depends on permission(s): Create Lead, Read Lead', s.getErrors()[0].getMessage());
        PermissionSet p = new PermissionSet(Name = 'W21a', Label = 'W21a');
        insert p;
        insert new ObjectPermissions(ParentId = p.Id, SobjectType = 'Lead', PermissionsRead = true, PermissionsCreate = true);
        update new PermissionSet(Id = p.Id, PermissionsTransferAnyLead = true);
        PermissionSet all = new PermissionSet(Id = p.Id, PermissionsViewAllData = true, PermissionsViewRoles = true, PermissionsViewSetup = true);
        for (String n : 'ViewDataLeakageEvents,ViewEventLogFiles,ViewPlatformEvents,ViewPublicDashboards,ViewPublicReports'.split(',')) all.put('Permissions' + n, true);
        s = Database.update(all, false);
        Assert.isTrue(s.getErrors()[0].getMessage().startsWith('Permission View All Data depends on permission(s): Read Account, '), s.getErrors()[0].getMessage());
        PermissionSet modify = new PermissionSet(Name = 'W21m', Label = 'W21m');
        s = Database.insert(new PermissionSet(Name = 'W21m', Label = 'W21m', PermissionsModifyAllData = true), false);
        for (String n : s.getErrors()[0].getMessage().substringAfter('): ').split(', ')) modify.put('Permissions' + n, true);
        modify.PermissionsModifyAllData = true;
        insert modify;
    }
}
