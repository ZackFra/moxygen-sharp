@IsTest
public class CoverageWide6DTest {
    static String seen = '';

    public class Node {
        public Integer v = 1;
        public Node next;
    }

    public virtual class Base {
        public Integer inherited = 1;
    }

    public class Job extends Base implements Queueable {
        public Integer n = 1;
        public final Integer f = 7;
        public transient Integer t = 5;
        public transient Boolean tb = true;
        public transient List<String> tl = new List<String>();
        public Integer prop { get; set; }
        public transient Integer tprop { get; set; }
        public Node a = new Node();
        public Node b;
        public Job self;
        public Account acc;
        public Account acc2;
        public List<Account> accs = new List<Account>();
        public List<SObject> wide;
        public Map<String, Node> m = new Map<String, Node>();
        public Map<String, List<String>> m2 = new Map<String, List<String>>{ 'k' => new List<String>{ 'x' } };
        public Map<Node, String> byNode = new Map<Node, String>();
        public Set<String> s = new Set<String>{ 'one' };
        public Object boxed = 3;
        public Type ty = CoverageWide6DTest.class;

        public Job() {
            b = a;
            a.next = a;
            self = this;
            prop = 8;
            tprop = 9;
            m.put('a', a);
            m.put(null, a);
            byNode.put(a, 'node');
        }

        public void execute(QueueableContext c) {
            Assert.areEqual(1, n);
            Assert.areEqual(1, inherited);
            Assert.areEqual(7, f);
            Assert.areEqual(8, prop);
            Assert.isNull(t);
            Assert.isNull(tb);
            Assert.isNull(tl);
            Assert.isNull(tprop);
            Assert.isTrue(a === b);
            Assert.isTrue(a.next === a);
            Assert.isTrue(self === this);
            Assert.areEqual(1, a.v);
            Assert.isTrue(m.get('a') === a);
            Assert.isTrue(m.get(null) === a);
            Assert.areEqual(2, m.size());
            Assert.areEqual(1, m2.get('k').size());
            Assert.isTrue(new List<Node>(byNode.keySet())[0] === a);
            Assert.areEqual(1, s.size());
            Assert.areEqual(3, boxed);
            Assert.areEqual('CoverageWide6DTest', ty.getName());
            Assert.isTrue(acc === acc2);
            Assert.isTrue(accs[0] === acc);
            Assert.areEqual('A', acc.Name);
            Assert.areEqual(1, accs.size());
            wide.add(new Account(Name = 'W'));
            Assert.areEqual(2, accs.size());
            n = 100;
            a.v = 100;
            acc.Name = 'job';
            seen += 'job ';
        }
    }

    public virtual class Batch implements Database.Batchable<String> {
        public Integer n = 1;
        public transient Integer t = 5;
        public Node node = new Node();
        public Iterable<String> start(Database.BatchableContext c) { log('S'); n += 10; t = 6; return new List<String>{ 'a' }; }
        public void execute(Database.BatchableContext c, List<String> scope) { log('E'); n += 100; t = 7; node.v++; }
        public void finish(Database.BatchableContext c) { log('F'); n += 1000; }
        void log(String phase) { seen += phase + n + '/' + t + '/' + node.v + ' '; }
    }

    public class StatefulBatch extends Batch implements Database.Stateful {}

    public class Ping implements Queueable {
        public CoverageStubService service;
        public void execute(QueueableContext c) { seen += service == null ? 'ping ' : service.overridden() + ' '; }
    }

    public class Sched implements Schedulable {
        public Integer n = 1;
        public void execute(SchedulableContext c) { seen += 'C' + n + ' '; n = 9; System.enqueueJob(new Ping()); }
    }

    public class Config extends Base {
        public Boolean flag = true;
        public List<String> items = new List<String>();
        public String label { get; set; }
        public Config() { label = 'default'; }
    }

    public static void onEvent() {
        System.schedule('wide6d event', '0 0 0 1 1 ? 2099', new Sched());
        throw new AsyncException('boom');
    }

    @IsTest
    static void queueableRunsOnACopy() { seen = '';
        Job j = new Job();
        j.acc = new Account(Name = 'A');
        j.acc2 = j.acc;
        j.accs.add(j.acc);
        j.wide = j.accs;
        Test.startTest();
        System.enqueueJob(j);
        j.n = 2;
        j.inherited = 2;
        j.a.v = 2;
        j.acc.Name = 'B';
        j.accs.add(new Account(Name = 'C'));
        j.m.put('z', null);
        j.m2.get('k').add('y');
        j.s.add('two');
        Test.stopTest();
        Assert.areEqual('job ', seen);
        Assert.areEqual(2, j.n);
        Assert.areEqual(2, j.a.v);
        Assert.areEqual(5, j.t);
        Assert.areEqual('B', j.acc.Name);
        Assert.areEqual(2, j.accs.size());
    }

    public class Queried implements Queueable {
        public Account acc;
        public void execute(QueueableContext c) {
            Assert.areEqual(1, acc.Contacts.size());
            Assert.isNotNull(acc.Owner.Id);
            try { Object o = acc.Industry; } catch (SObjectException e) { seen += 'unqueried'; }
        }
    }

    @IsTest
    static void copiedRecordsKeepTheirQueryShape() { seen = '';
        Account a = new Account(Name = 'K');
        insert a;
        insert new Contact(LastName = 'c', AccountId = a.Id);
        Queried q = new Queried();
        q.acc = [SELECT Name, Owner.Id, (SELECT Id FROM Contacts) FROM Account WHERE Id = :a.Id];
        Test.startTest();
        System.enqueueJob(q);
        Test.stopTest();
        Assert.areEqual('unqueried', seen);
    }

    @IsTest
    static void stubsTravelWithTheirProvider() { seen = '';
        CoverageStubRecorder recorder = new CoverageStubRecorder();
        recorder.reply = 'stub';
        Ping p = new Ping();
        p.service = (CoverageStubService) Test.createStub(CoverageStubService.class, recorder);
        Test.startTest();
        System.enqueueJob(p);
        recorder.reply = 'changed';
        Test.stopTest();
        Assert.areEqual('stub ', seen);
        Assert.areEqual(0, recorder.calls);
    }

    @IsTest
    static void batchesRunOnCopies() { seen = '';
        Batch plain = new Batch();
        StatefulBatch stateful = new StatefulBatch();
        Test.startTest();
        Database.executeBatch(plain, 5);
        Database.executeBatch(stateful, 5);
        plain.n = 2;
        stateful.n = 2;
        Test.stopTest();
        Assert.areEqual('S1/null/1 E1/null/1 F1/null/1 S1/null/1 E11/null/1 F111/null/2 ', seen);
        Assert.areEqual(2, plain.n);
        Assert.areEqual(2, stateful.n);
        Assert.areEqual(1, stateful.node.v);
    }

    @IsTest
    static void scheduledJobsRunOnCopies() { seen = '';
        Sched s = new Sched();
        Test.startTest();
        System.schedule('wide6d', '0 0 0 1 1 ? 2099', s);
        s.n = 2;
        Test.stopTest();
        Assert.areEqual('C1 ', seen);
        Assert.areEqual(2, s.n);
        Assert.areEqual(1, [SELECT COUNT() FROM AsyncApexJob WHERE JobType = 'Queueable']);
    }

    @IsTest
    static void jsonSkipsInitializers() { seen = '';
        Config c = (Config) JSON.deserialize('{"flag":false}', Config.class);
        Assert.isFalse(c.flag);
        Assert.isNull(c.inherited);
        Assert.isNull(c.items);
        Assert.isNull(c.label);
    }

    @IsTest
    static void platformErrors() { seen = '';
        List<Id> none;
        try { new Set<Id>(none); Assert.fail('null set source'); } catch (NullPointerException e) {}
        Id comment = Id.valueOf(CaseComment.SObjectType.getDescribe().getKeyPrefix() + '000000000001');
        try { comment.getSObjectType(); Assert.fail('no type'); } catch (SObjectException e) {
            Assert.isTrue(e.getMessage().startsWith('Cannot locate Apex Type for ID'));
        }
        try {
            Database.queryWithBinds('SELECT Id, NoSuchField__c FROM Account', new Map<String, Object>(), AccessLevel.SYSTEM_MODE);
            Assert.fail('unknown field');
        } catch (QueryException e) {}
    }

    @IsTest
    static void eventTriggersOwnTheirJobs() { seen = '';
        EventBus.publish(new CoverageCommit__e(Message__c = 'wide6d'));
        Test.getEventBus().deliver();
        User owner = [SELECT UserType FROM User WHERE Id IN (SELECT OwnerId FROM CronTrigger WHERE CronJobDetail.Name = 'wide6d event')];
        Assert.areEqual('AutomatedProcess', owner.UserType);
    }
}
