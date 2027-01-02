@IsTest
private class CoverageWide12CTest {
    static List<String> seen = new List<String>();
    static String mode = '';

    @future
    static void later(String tag, List<Id> ids) {
        seen.add(tag);
        if (mode == 'future') probe();
    }

    static void probe() {
        try { later('x', null); } catch (AsyncException e) { seen.add(e.getMessage()); }
        try { Database.executeBatch(new Words(1)); } catch (AsyncException e) { seen.add(e.getMessage()); }
    }

    static String job(Id jobId) {
        AsyncApexJob row = [SELECT Status, JobItemsProcessed, TotalJobItems FROM AsyncApexJob WHERE Id = :jobId];
        return row.Status + ' ' + row.JobItemsProcessed + '/' + row.TotalJobItems;
    }

    class Job implements Queueable, Finalizer {
        public void execute(QueueableContext context) {
            if (mode == 'plain') { seen.add('Q'); return; }
            seen.add(AsyncInfo.getCurrentQueueableStackDepth() + ':' + AsyncInfo.getMaximumQueueableStackDepth() + ':' + AsyncInfo.getMinimumQueueableDelayInMinutes());
            seen.add(String.valueOf(Request.getCurrent().getQuiddity()));
            if (mode == 'final') { System.attachFinalizer(this); return; }
            if (mode == 'reset') {
                AsyncOptions again = new AsyncOptions();
                again.MaximumQueueableStackDepth = 4;
                try { System.enqueueJob(new Job(), again); } catch (AsyncException e) { seen.add(e.getMessage()); }
                return;
            }
            try { System.enqueueJob(new Job()); } catch (AsyncException e) { seen.add(e.getMessage()); }
        }
        public void execute(FinalizerContext context) {
            seen.add(job(context.getAsyncApexJobId()));
            seen.add(Limits.getLimitFutureCalls() + '/' + Limits.getLimitQueries());
            mode = 'plain';
            System.enqueueJob(new Job());
        }
    }

    class Words implements Database.Batchable<String> {
        Integer count;
        Words(Integer count) { this.count = count; }
        public Iterable<String> start(Database.BatchableContext context) {
            seen.add('S ' + job(context.getJobId()));
            if (mode == 'batch') probe();
            if (mode == 'plain') System.enqueueJob(new Job());
            Integer used = [SELECT COUNT() FROM Account];
            List<String> rows = new List<String>();
            for (Integer i = 0; i < count; i++) rows.add('w');
            return rows;
        }
        public void execute(Database.BatchableContext context, List<String> scope) {
            seen.add('E ' + Limits.getQueries() + ' ' + context.getChildJobId());
            seen.add(job(context.getJobId()));
            if (mode == 'batch') probe();
        }
        public void finish(Database.BatchableContext context) {
            seen.add('F ' + job(context.getJobId()));
        }
    }

    class Rows implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext context) {
            seen.add('' + context.getChildJobId());
            return Database.getQueryLocator([SELECT Id FROM Account]);
        }
        public void execute(Database.BatchableContext context, List<SObject> scope) {
            seen.add(job(context.getChildJobId()));
        }
        public void finish(Database.BatchableContext context) {
            seen.add('' + context.getChildJobId());
        }
    }

    class Nightly implements Schedulable {
        public void execute(SchedulableContext context) {
            seen.add(String.valueOf(Request.getCurrent().getQuiddity()));
            Database.executeBatch(new Words(1));
        }
    }

    static String log() { return String.join(seen, '|'); }

    @IsTest
    static void futuresAndBatchesAreRefusedInBatchWork() {
        seen.clear();
        mode = 'batch';
        Test.startTest();
        Database.executeBatch(new Words(1));
        Test.stopTest();
        String refused = 'Future method cannot be called from a future or batch method: CoverageWide12CTest.later(String, List<Id>)'
            + '|Database.executeBatch cannot be called from a batch start, batch execute, or future method.';
        Assert.areEqual('S Preparing 0/0|' + refused + '|E 0 null|Processing 0/1|' + refused + '|F Completed 1/1', log());
    }

    @IsTest
    static void futuresRefuseNestedFutures() {
        seen.clear();
        mode = 'future';
        Test.startTest();
        later('a', null);
        Test.stopTest();
        Assert.areEqual(3, seen.size());
        Assert.isTrue(seen[1].startsWith('Future method cannot be called'));
    }

    @IsTest
    static void chainsNeedAStackDepthInTests() {
        seen.clear();
        mode = '';
        Test.startTest();
        System.enqueueJob(new Job(), 4);
        Test.stopTest();
        Assert.areEqual('1:null:4|RUNTEST_ASYNC|Maximum stack depth has been reached.', log());
    }

    @IsTest
    static void chainsInheritTheirLimit() {
        AsyncOptions options = new AsyncOptions();
        options.MaximumQueueableStackDepth = 2;
        seen.clear();
        mode = '';
        Test.startTest();
        System.enqueueJob(new Job(), options);
        Test.stopTest();
        Assert.areEqual('1:2:null|RUNTEST_ASYNC|2:2:null|RUNTEST_ASYNC|Maximum stack depth has been reached.', log());
    }

    @IsTest
    static void stackDepthCannotBeReset() {
        mode = 'reset';
        AsyncOptions options = new AsyncOptions();
        options.MaximumQueueableStackDepth = 2;
        seen.clear();
        Test.startTest();
        System.enqueueJob(new Job(), options);
        Test.stopTest();
        Assert.areEqual('Cannot reset Maximum Queueable Stack Depth in a queueable', seen[2]);
    }

    @IsTest
    static void finalizersSeeTheFinishedJob() {
        seen.clear();
        mode = 'final';
        Test.startTest();
        System.enqueueJob(new Job());
        Test.stopTest();
        Assert.areEqual('1:null:null|RUNTEST_ASYNC|Completed 0/0|1/100|Q', log());
    }

    @IsTest
    static void asyncArgumentsAreChecked() {
        List<String> errors = new List<String>();
        try { Database.executeBatch(new Words(1), 0); } catch (InvalidParameterValueException e) { errors.add(e.getMessage()); }
        try { System.enqueueJob(new Job(), 11); } catch (InvalidParameterValueException e) { errors.add(e.getMessage()); }
        try { AsyncInfo.hasMaxStackDepth(); } catch (AsyncException e) { errors.add(e.getMessage()); }
        try { System.schedule('a', '0 */5 * * * ?', new Nightly()); } catch (StringException e) { errors.add(e.getMessage()); }
        try { System.schedule('b', '0 0 1 * * *', new Nightly()); } catch (StringException e) { errors.add(e.getMessage()); }
        try { System.schedule('c', '0 0 1 1 1 ? 2001', new Nightly()); } catch (AsyncException e) { errors.add(e.getMessage()); }
        Assert.areEqual(6, errors.size(), String.join(errors, '|'));
        Assert.areEqual('batchSize must be greater than or equal to one', errors[0]);
        Assert.areEqual('Delay must be less than or equal to 10 minutes', errors[1]);
        Assert.areEqual('Seconds and minutes must be specified as integers: 0 */5 * * * ?', errors[3]);
    }

    @IsTest
    static void batchPhasesAreSeparate() {
        seen.clear();
        mode = 'plain';
        Test.startTest();
        Database.executeBatch(new Words(1));
        Test.stopTest();
        Assert.areEqual('S Preparing 0/0|Q|E 0 null|Processing 0/1|F Completed 1/1', log());
    }

    @IsTest
    static void emptyBatchesHaveNoItems() {
        seen.clear();
        mode = '';
        Test.startTest();
        Database.executeBatch(new Words(0));
        Test.stopTest();
        Assert.areEqual('S Preparing 0/0|F Completed 0/0', log());
    }

    @IsTest
    static void locatorBatchesHaveAChildJob() {
        insert new Account(Name = 'a');
        seen.clear();
        mode = '';
        Test.startTest();
        Database.executeBatch(new Rows());
        Test.stopTest();
        Assert.areEqual('null|Queued 0/1|null', log());
    }

    @IsTest
    static void scheduledJobsStayQueuedInTests() {
        seen.clear();
        mode = '';
        Test.startTest();
        Id triggerId = System.schedule('nightly', '0 0 1 * * ?', new Nightly());
        Test.stopTest();
        Assert.areEqual('RUNTEST_ASYNC', log());
        AsyncApexJob row = [SELECT Status, MethodName FROM AsyncApexJob WHERE CronTriggerId = :triggerId];
        Assert.areEqual('Queued', row.Status);
        Assert.isNull(row.MethodName);
        Assert.areEqual(1, [SELECT COUNT() FROM AsyncApexJob WHERE JobType = 'BatchApex' AND Status = 'Queued']);
    }

    @IsTest
    static void abortedJobsExplainThemselves() {
        Id jobId = System.enqueueJob(new Job());
        System.abortJob(jobId);
        AsyncApexJob row = [SELECT Id, ExtendedStatus FROM AsyncApexJob WHERE Id = :jobId];
        Assert.areEqual('job ' + row.Id + ' aborted', row.ExtendedStatus);
    }

    @IsTest
    static void formulaClockKeepsMilliseconds() {
        FormulaEval.FormulaInstance clock = Formula.builder().withType(Account.SObjectType)
            .withReturnType(FormulaEval.FormulaReturnType.DATETIME).withFormula('NOW()').build();
        Long before = Datetime.now().getTime();
        Long first = ((Datetime) clock.evaluate(new Account())).getTime();
        Assert.isTrue(first >= before - 5, 'fresh clock');
        while (Datetime.now().getTime() < first + 20) {}
        Long second = ((Datetime) clock.evaluate(new Account())).getTime();
        Assert.isTrue(second >= first + 15, 'clock advances');

        CoverageFormula__c record = new CoverageFormula__c(Name = 'Clock');
        insert record;
        Datetime stored = [SELECT NowStamp__c FROM CoverageFormula__c WHERE Id = :record.Id].NowStamp__c;
        Assert.areEqual(0, stored.millisecond());
    }

    @IsTest
    static void metadataNumbersCarryTheirScale() {
        CoverageDefaults__mdt row = [SELECT Num__c, Expr__c FROM CoverageDefaults__mdt WHERE DeveloperName = 'Bare'];
        Assert.areEqual('7.50', String.valueOf(row.Num__c));
        Assert.areEqual('5.00', String.valueOf(row.Expr__c));
        CoverageDefaults__mdt fresh = (CoverageDefaults__mdt) CoverageDefaults__mdt.SObjectType.newSObject(null, true);
        Assert.areEqual('7.50', String.valueOf(fresh.Num__c));
        Assert.areEqual('7.5', String.valueOf(CoverageDefaults__mdt.getInstance('Bare').Num__c));
    }

    @IsTest
    static void setCreatedDateKeepsWholeSeconds() {
        Account a = new Account(Name = 'a');
        insert a;
        Test.setCreatedDate(a.Id, Datetime.newInstance(1600000000789L));
        Assert.areEqual(1600000000000L, [SELECT CreatedDate FROM Account WHERE Id = :a.Id].CreatedDate.getTime());
    }
}
