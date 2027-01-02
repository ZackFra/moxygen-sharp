@IsTest
private class CoverageWide2LangTest {
    interface Marker {}
    class Hashed implements Marker {
        public override Integer hashCode() { return 7; }
        public String me() { return toString(); }
    }
    abstract class Job implements Schedulable {}
    class MyJob extends Job { public void execute(SchedulableContext sc) { ran = true; } }
    static Boolean ran = false;
    private String field { private get { return field + '!'; } private set; }
    protected Integer size { protected get; private set; }
    class Nums { Integer expected = 2; Integer rangeEnd = 3; Boolean ok() { return this.expected <= rangeEnd; } }
    String expected = 'a'; String rangeEnd = 'b';

    static Integer string() { return 4; }
    static Integer cb() { return 5; }
    static String pick(Decimal d) { return 'd'; }
    static String pick(Integer d) { return 'i'; }

    @IsTest static void syntax() {
        System.assertEquals(null, new Account(
 // nothing
 ).Name);
        Integer n = 0;
        For (Integer i = 0; i < 2; i++) { n++; }
        System.assertEquals(2, n);
        System.assertEquals('ab', 'a' + + 'b');
        System.assertEquals(4, string());
        Integer first = cb();
        Integer cb = cb();
        System.assertEquals(first, cb);
        System.assertEquals('d', pick((Decimal) null));
        System.assertEquals(null, (Integer) null);
        System.assertEquals(1, CoverageListSetting__c.getall().size() + 1);
        CoverageWide2LangTest t = new CoverageWide2LangTest();
        t.field = 'x';
        t.size = 3;
        System.assertEquals('x!', t.field);
        System.assertEquals(3, t.size);
        System.assert(new Nums().ok());
        Double d = 2.6;
        Integer r = Math.round(d * 1);
        System.assertEquals(3, r);
        Task a = new Task(Subject = 'n');
        a.put('ReminderDateTime', Datetime.newInstance(2020, 1, 2));
        System.assertEquals('2020', ((Datetime) a.get ('ReminderDateTime')).format('yyyy'));
        System.assertEquals('z', (String) new List<String>{'z'}[0]);
        Boolean failed = false;
        try { Object o = 'x'; o = (System.JSON) o; } catch (TypeException e) { failed = true; }
        System.assert(failed);
    }

    @IsTest static void structure() {
        System.assertEquals(7, new Hashed().hashCode());
        System.assertNotEquals(null, new Hashed().me());
        Schedulable s = new MyJob();
        s.execute(null);
        System.assert(ran);
        Wide2Outer wide2Outer = new Wide2Outer(Wide2Outer.type.STR);
        System.assert(Wide2Outer.type == Wide2Outer.type.STR);
        System.assertEquals('a', new Wide2Outer.Child().build());
        Test.startTest();
        Wide2Outer.later(new Map<String, String>{'k' => 'f'}, new Map<String, String>{'k' => 'g'});
        Test.stopTest();
        System.assertNotEquals(null, CoverageAsyncFlagStore.recorded('fg'));
        insert new Account(Name = 'fg');
        for (Account account : [SELECT Id, Name FROM Account]) System.assertNotEquals(null, Account.Id);
        System.assertEquals(1, [SELECT COUNT() FROM Account]);
        // Only compilation is covered here: the mock database cannot load Location records.
        if (ran == false) { List<Schema.Location> locs = [SELECT Id FROM Location LIMIT 1]; }
    }
}
