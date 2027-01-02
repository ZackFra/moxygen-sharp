@IsTest
private class CoverageAsyncCompatTest {
    static List<String> seen = new List<String>();

    public class Job implements Queueable {
        public void execute(QueueableContext context) { seen.add(String.valueOf(context.getJobId())); }
    }

    public class Nightly implements Schedulable {
        public void execute(SchedulableContext context) { seen.add('nightly'); }
    }

    public virtual class WordBatch implements Database.Batchable<String> {
        List<String> state = new List<String>();
        public Iterable<String> start(Database.BatchableContext context) {
            state.add('start');
            return new List<String>{ 'x', 'y' };
        }
        public void execute(Database.BatchableContext context, List<String> scope) {
            state.addAll(scope);
            seen.add('run:' + String.join(state, ','));
        }
        public void finish(Database.BatchableContext context) { seen.add('end:' + String.join(state, ',')); }
    }

    public class StatefulWords extends WordBatch implements Database.Stateful {}

    public class Counter implements Database.Batchable<Integer>, Iterable<Integer>, Iterator<Integer> {
        Integer i = 0;
        public Iterable<Integer> start(Database.BatchableContext context) { return this; }
        public Iterator<Integer> iterator() { return this; }
        public Boolean hasNext() { return i < 3; }
        public Integer next() { i++; return i; }
        public void execute(Database.BatchableContext context, List<Integer> scope) {
            for (Integer n : scope) seen.add(String.valueOf(n));
        }
        public void finish(Database.BatchableContext context) {}
    }

    public virtual class Base { }
    public class Once extends Base implements Iterator<String> {
        Boolean done = false;
        public Boolean hasNext() { return !done; }
        public String next() { done = true; return 'once'; }
    }

    static User tokyoUser() {
        User u = new User(LastName = 'Tokyo', Alias = 'tok', Email = 'tok@example.com', Username = 'tok.compat@example.com',
            TimeZoneSidKey = 'Asia/Tokyo', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = UserInfo.getProfileId());
        insert u;
        return u;
    }

    @IsTest
    static void cronExpressionsAreEvaluated() {
        seen.clear();
        Boolean rejected = false;
        try { System.schedule('bad', 'nonsense', new Nightly()); } catch (StringException e) { rejected = true; }
        Assert.isTrue(rejected, 'invalid cron');
        Id job = System.schedule('once', '0 30 6 15 3 ? 2099', new Nightly());
        Datetime fire = [SELECT NextFireTime FROM CronTrigger WHERE Id = :job].NextFireTime;
        Assert.areEqual(Datetime.newInstance(2099, 3, 15, 6, 30, 0), fire, 'fixed date');
        Id weekly = System.schedule('weekly', '0 0 8 ? * MON-FRI', new Nightly());
        Datetime next = [SELECT NextFireTime FROM CronTrigger WHERE Id = :weekly].NextFireTime;
        Assert.areEqual(8, next.hour(), 'hour');
        Assert.isTrue(next > Datetime.now(), 'future');
        Assert.isFalse(next.format('EEEE') == 'Saturday' || next.format('EEEE') == 'Sunday', 'weekday');
    }

    @IsTest
    static void scheduleBatchCreatesCronTrigger() {
        seen.clear();
        Test.startTest();
        Id job = System.scheduleBatch(new WordBatch(), 'later', 5);
        CronTrigger pending = [SELECT CronJobDetail.Name, NextFireTime FROM CronTrigger WHERE Id = :job];
        Assert.areEqual('later', pending.CronJobDetail.Name, 'name');
        Assert.isTrue(pending.NextFireTime > Datetime.now(), 'delayed');
        Assert.areEqual(0, seen.size(), 'deferred');
        Test.stopTest();
        Assert.areEqual(0, seen.size(), 'batch stays queued in tests');
        Assert.areEqual(1, [SELECT COUNT() FROM AsyncApexJob WHERE JobType = 'BatchApex' AND Status = 'Queued'], 'queued batch');
    }

    @IsTest
    static void batchStateFollowsStateful() {
        seen.clear();
        Test.startTest();
        Database.executeBatch(new WordBatch(), 2);
        Database.executeBatch(new StatefulWords(), 2);
        Test.stopTest();
        Assert.areEqual('run:x,y|end:|run:start,x,y|end:start,x,y', String.join(seen, '|'), 'state');
    }

    @IsTest
    static void customIterators() {
        seen.clear();
        Test.startTest();
        Database.executeBatch(new Counter());
        Test.stopTest();
        Assert.areEqual('1,2,3', String.join(seen, ','), 'custom iterable');
        Iterator<String> it = new Once();
        Assert.isTrue(it.hasNext(), 'derived iterator');
        Assert.areEqual('once', it.next(), 'derived value');
        Assert.isFalse(it.hasNext(), 'exhausted');
    }

    @IsTest
    static void enqueuedJobIds() {
        seen.clear();
        Test.startTest();
        Id job = System.enqueueJob(new Job());
        Assert.areEqual(15, String.valueOf(job).length(), 'short form');
        List<Id> jobs = new List<Id>{ job };
        Assert.areEqual(1, [SELECT COUNT() FROM AsyncApexJob WHERE Id IN :jobs], 'list bind');
        Test.stopTest();
        Assert.areEqual(18, seen[0].length(), 'long form');
        Assert.areEqual(job, Id.valueOf(seen[0]), 'same job');
    }

    @IsTest
    static void duplicateSignaturesAreRejected() {
        seen.clear();
        AsyncOptions options = new AsyncOptions();
        options.DuplicateSignature = QueueableDuplicateSignature.Builder().addString('k').addInteger(1).build();
        Test.startTest();
        System.enqueueJob(new Job(), options);
        Boolean rejected = false;
        try { System.enqueueJob(new Job(), options); } catch (DuplicateMessageException e) { rejected = true; }
        Assert.isTrue(rejected, 'duplicate');
        Test.stopTest();
        Assert.areEqual(1, seen.size(), 'one job');
        Assert.isNotNull(System.enqueueJob(new Job(), options), 'released after running');
    }

    @IsTest
    static void runAsUsesIdentityAndZone() {
        seen.clear();
        User u = tokyoUser();
        Assert.areNotEqual(UserInfo.getUserId(), u.Id, 'distinct user');
        Datetime utc = Datetime.newInstanceGmt(2024, 1, 1, 18, 0, 0);
        System.runAs(u) {
            Assert.areEqual('tok.compat@example.com', UserInfo.getUserName(), 'username');
            Assert.areEqual(3, utc.hour(), 'local hour');
            Assert.areEqual(2, utc.date().day(), 'local date');
            Assert.areEqual('2024-01-02 03', utc.format('yyyy-MM-dd HH'), 'local format');
            Assert.areEqual(utc, Datetime.newInstance(2024, 1, 2, 3, 0, 0), 'local constructor');
        }
        Assert.areEqual(18, utc.hour(), 'restored');
    }

    @IsTest
    static void scopeMineFiltersByOwner() {
        seen.clear();
        User u = tokyoUser();
        insert new Contact(LastName = 'Mine');
        System.runAs(u) {
            insert new List<Contact>{ new Contact(LastName = 'Theirs'), new Contact(LastName = 'Other') };
            Assert.areEqual(2, [SELECT COUNT() FROM Contact USING SCOPE mine], 'count');
            List<Contact> rows = [SELECT LastName FROM Contact USING SCOPE mine WHERE LastName = 'Mine' OR LastName = 'Theirs' ORDER BY LastName];
            Assert.areEqual(1, rows.size(), 'filtered');
            Assert.areEqual('Theirs', rows[0].LastName, 'owned');
        }
    }

    @IsTest
    static void stopTestRestoresLimits() {
        seen.clear();
        insert new Contact(LastName = 'Before');
        Integer before = Limits.getDmlStatements();
        Test.startTest();
        Assert.areEqual(0, Limits.getDmlStatements(), 'fresh');
        insert new Contact(LastName = 'A');
        insert new Contact(LastName = 'B');
        Test.stopTest();
        Assert.areEqual(before, Limits.getDmlStatements(), 'restored');
    }

    @IsTest
    static void missingStaticResourceThrows() {
        seen.clear();
        String message;
        try { Test.loadData(Contact.SObjectType, 'NoSuchResource'); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Static Resource not found: NoSuchResource', message, 'missing');
    }
}
