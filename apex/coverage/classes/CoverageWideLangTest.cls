@IsTest
private class CoverageWideLangTest {
    static final String LAST_WEEK = 'LAST_WEEK';
    static Integer is = 3;
    static Integer is(Integer n) { return n + 1; }

    static Integer sum(final Integer a, final List<Integer> rest) {
        Integer total = a;
        for (Integer r : rest) total += r;
        return total;
    }

    public Interface Greeter { String greet(); }
    class Hello Implements Greeter { public String greet() { return 'hi'; } }

    abstract class Shape { abstract Integer sides(); }
    class Square extends Shape { Integer sides() { return 4; } }

    abstract class Partial implements Greeter { public Integer one() { return 1; } }
    class Whole extends Partial { public String greet() { return 'whole'; } }

    class Fields {
        final Integer a = 2;
        final Integer b = a * 5;
        Integer c = a + 1, d = a + 2;
        String wideRight = 'r';
        String choose(Boolean x) { return x ? 'l' : wideRight; }
    }

    virtual class Walker implements Iterator<Object>, Iterable<Object> {
        protected Iterator<Object> iterator;
        Walker(Iterator<Object> iterator) { this.iterator = iterator; }
        public virtual Boolean hasNext() { return iterator.hasNext(); }
        public virtual Object next() { return iterator.next(); }
        public Iterator<Object> iterator() { return this; }
    }
    class SubWalker extends Walker {
        SubWalker(Iterator<Object> iterator) { super(iterator); }
        public override Object next() { return iterator.next(); }
    }

    interface More extends Iterator<Object> { Integer extra(); }
    class MoreImpl implements More {
        Boolean done = false;
        public Boolean hasNext() { return !done; }
        public Object next() { done = true; return 7; }
        public Integer extra() { return 1; }
    }

    class Cmp implements Comparator {
        public Integer compare(Object a, Object b) { return (Integer) b - (Integer) a; }
    }

    class Boom extends Exception {
        public override String getMessage() { return 'boom'; }
    }

    class MyOp extends WideLangOuter.Op {
        public override Integer apply(Mode m) { return m == Mode.UP ? 1 : 2; }
    }

    class MyDb extends WideLangOuter.Database {
        public override Database.SaveResult save(Account a) { return super.save(a); }
    }

    abstract class BaseBatch implements Database.Batchable<SObject> {
        public abstract Database.QueryLocator start(Database.BatchableContext bc);
        public void execute(Database.BatchableContext bc, List<SObject> rows) {}
        public void finish(Database.BatchableContext bc) {}
    }
    class MyBatch extends BaseBatch {
        public override Database.QueryLocator start(Database.BatchableContext bc) { return Database.getQueryLocator('SELECT Id FROM Account'); }
    }

    static Map<String, List<Integer>> pick(Object value) { return new Map<String, List<Integer>>(); }
    static Integer count(Iterator<Object> it) { Integer n = 0; while (it.hasNext()) { it.next(); n++; } return n; }
    static Integer count(Set<String> s) { return -1; }
    static Iterator<Object> widen(More m) { return m; }

    @IsTest static void syntaxForms() {
        System.assertEquals(6, sum(1, new List<Integer>{2, 3}));
        System.assertEquals('LAST_WEEK', LAST_WEEK);
        System.assertEquals(0, pick(1).size());
        transient String t = 'a';
        t += + 'b';
        System.assertEquals('ab', t);
        Object o = new List<Object>{1};
        Boolean hit = false;
        if (o instanceof List<Object>) hit = true;
        System.assert(hit);
        Set<String> keys = new Set<String>{'k'};
        String first = new List<String>(keys)[0];
        System.assertEquals('k', first);
        Integer[][] grid = new Integer[][]{};
        grid.add(new List<Integer>{4});
        System.assertEquals(4, grid[0][0]);
        List<Integer> parsed = (List<Integer>) JSON.deserialize('[1,2]', Integer[].class);
        System.assertEquals(2, parsed.size());
        Boolean failed = false;
        try { Integer z = 1 / 0; } catch (MathException e) { failed = true; }
        System.assert(failed);
    }

    @IsTest static void names() {
        System.assertEquals(3, is);
        System.assertEquals(5, is(4));
        System.assertEquals(3, CoverageWideLangTest.is);
        System.assertEquals('xxa', WideLangOuter.twice('a'));
        System.assertEquals('xa', WideLangOuter.WideLangOuter('a'));
    }

    @IsTest static void structure() {
        Greeter g = new Hello();
        System.assertEquals('hi', g.greet());
        Shape s = new Square();
        System.assertEquals(4, s.sides());
        Greeter w = new Whole();
        System.assertEquals('whole', w.greet());
        System.assertEquals(10, new Fields().b);
        System.assertEquals(4, new Fields().d);
        System.assertEquals('r', new Fields().choose(false));
        Exception e = new Boom();
        System.assertEquals('boom', e.getMessage());
        System.assertEquals(1, new MyOp().apply(WideLangOuter.Mode.UP));
        System.assert(new MyDb().save(new Account(Name = 'a')).isSuccess());
        System.assertNotEquals(null, new MyBatch().start(null));
        List<Integer> nums = new List<Integer>{1, 3, 2};
        nums.sort(new Cmp());
        System.assertEquals(3, nums[0]);
    }

    @IsTest static void iterators() {
        Walker w = new SubWalker(new List<Object>{'a', 'b'}.iterator());
        System.assertEquals('a', w.iterator().next());
        Iterator<String> strs = new List<String>{'a', 'b'}.iterator();
        System.assertEquals(2, count(strs));
        Iterator<Object> cast = (Iterator<Object>) new List<String>{'z'}.iterator();
        System.assertEquals('z', cast.next());
        System.assertEquals(1, count(widen(new MoreImpl())));
        System.assertEquals(3, new List<Object>(3).size());
    }

    @IsTest static void conversions() {
        Object a = 'a', b = 'b';
        System.assert((String) a < (String) b);
        Time t1 = Time.newInstance(1, 0, 0, 0), t2 = Time.newInstance(2, 0, 0, 0);
        Integer c = t1 == t2 ? 0 : (t1 > t2 ? 1 : -1);
        System.assertEquals(-1, c);
        Account acc = new Account(NumberOfEmployees = 5);
        System.assertEquals(1, Math.mod(acc.NumberOfEmployees, 2));
        List<Id> ids = '001000000000001,001000000000002'.split(',');
        System.assertEquals(2, ids.size());
        Account named = new Account(Name = '001000000000001');
        List<Id> more = named.Name.split(',');
        System.assertEquals(1, more.size());
        Object raw = ids[0];
        Id i = (id)raw;
        System.assertNotEquals(null, i);
        Long l = 8L; Decimal sh = 1;
        System.assertEquals(4L, l >> sh.longValue());
    }

    @IsTest static void legacyMetadataAndCalls() {
        insert new WideLegacy__c(SetupOwnerId = UserInfo.getOrganizationId(), On__c = true, Count__c = 2);
        WideLegacy__c cfg = WideLegacy__c.getOrgDefaults();
        System.assert(cfg.On__c);
        Datetime now = Datetime.newInstance(2020, 1, 1, 12, 0, 0);
        System.assertEquals(now.addHours(-2), now.addHours(-cfg.Count__c.intValue()));
        Decimal one = 1;
        System.assertEquals(3, Math.sqrt(one * 9));
        System.assertEquals('HttpCalloutMock', HTTPCalloutMock.class.getName().removeStart('System.'));
        insert new Account(Name = 'Wide');
        Id accId = [SELECT Id FROM Account LIMIT 1].Id;
        System.assertNotEquals(null, accId);
    }
}
