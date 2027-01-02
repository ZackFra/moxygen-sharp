@IsTest
private class CoverageWide3Z2Test {
    private static final Integer LIMIT_SIZE = 200;
    private static Map<String, String> cache = new Map<String, String>{ 'k' => 'v' };

    public static Contact contact {
        get {
            if (contact == null) contact = [SELECT Id, LastName FROM Contact LIMIT 1];
            return contact;
        }
        set;
    }

    public class Reader {
        public Integer count;
        public Reader(String label, Map<String, Object> tokens) { count = tokens.size(); }
        public String read() { return cache.get('k'); }
    }

    public interface Iterator {
        Boolean hasNext();
        Object next();
    }

    public virtual class Walker implements Iterator {
        public virtual Boolean hasNext() { return true; }
        public virtual Object next() { return 'x'; }
    }

    public class Done extends Walker implements Iterator {
        public override Boolean hasNext() { return false; }
    }

    public abstract class Pending implements Iterator { }

    private static Double parse(Object p) {
        if (p == null) return null;
        return Decimal.valueOf((String) p);
    }

    public class Source {
        public Object get() { return 'text'; }
    }

    @IsTest
    static void conditionalMathArgument() {
        Integer size = null;
        Assert.areEqual(20, Math.min(size != null ? size : 20, LIMIT_SIZE));
        Assert.areEqual(200, Math.max(size != null ? size : 20, LIMIT_SIZE));
    }

    @IsTest
    static void outerFieldAndQualifiedSystem() {
        System.System.debug('hello');
        Assert.areEqual('v', new Reader('a', new Map<String, Id>{ 'id' => UserInfo.getUserId() }).read());
        Assert.areEqual(1, new CoverageWide3Z2Test.Reader('a', new Map<String, Id>{ 'id' => UserInfo.getUserId() }).count);
    }

    @IsTest
    static void queryForms() {
        insert new Contact(LastName = 'L');
        Assert.areEqual('L', contact.LastName);
        Contact c = [SELECT Id, LastName FROM Contact LIMIT 1]?.get(0);
        Assert.areEqual('L', c.LastName);
        Assert.areEqual(1, [SELECT Id FROM Contact]?.size());
    }

    @IsTest
    static void castsAndConversions() {
        Assert.areEqual(2.5, parse('2.5'));
        CoverageNode__c n = new CoverageNode__c();
        n.Up__r = new CoverageNode__c(Weight__c = 4);
        Integer next = (Integer) n.Up__r.Weight__c + 1;
        Assert.areEqual(5, next);
        Source s = new Source();
        String text = (String) s
            .get();
        Assert.areEqual('text', text);
        Messaging.CustomNotification bell = new Messaging.CustomNotification('t', 'title', 'body', 'target');
        bell.send(new Set<String>{ UserInfo.getUserId() });
    }

    @IsTest
    static void triggerNamedLikeObject() {
        Lead l = new Lead(LastName = 'wide3', Company = 'c');
        insert l;
        Assert.areEqual('renamed', [SELECT Company FROM Lead WHERE Id = :l.Id].Company);
    }

    public class Again implements Schedulable {
        public void execute(SchedulableContext sc) {
            runs++;
            System.schedule('again' + runs, '0 0 1 * * ?', new Again());
        }
    }
    public static Integer runs = 0;

    private static String typeOf(Object o) {
        try { Datetime d = (Datetime) o; } catch (TypeException e) {
            return e.getMessage().substringAfter('Invalid conversion from runtime type ').substringBefore(' to Datetime');
        }
        return null;
    }

    @IsTest
    static void soqlForms() {
        insert new Account(Name = 'a Triggered');
        Assert.areEqual(1, Database.query('SELECT Id FROM Account WHERE(Name = \'a Triggered\')').size());
        Date tomorrow = Date.today().addDays(3);
        Assert.areEqual(1, [SELECT Id FROM Account WHERE CreatedDate < :tomorrow].size());
        Assert.areEqual(1, [SELECT Id FROM Account WHERE DAY_ONLY(convertTimezone(CreatedDate)) <= :tomorrow].size());
    }

    @IsTest
    static void moreSoqlForms() {
        insert new Contact(LastName = 'O\'Neil');
        String q = String.escapeSingleQuotes('O\'Neil');
        Assert.areEqual(1, Database.query('SELECT Id FROM Contact WHERE LastName LIKE \'%' + q + '%\'').size());
        Assert.areEqual(1, Database.countQuery('SELECT COUNT() FROM Contact WHERE LastName = \'' + q + '\''));
        Assert.areEqual(1, Database.query('SELECT Id FROM Contact WHERE LastName IN (\'x\', \'' + q + '\')').size());
        Assert.areEqual(0, Database.query('SELECT Id FROM Account LIMIT 5 OFFSET 2000').size());
        Boolean failed = false;
        try { Database.getQueryLocator('SELECT Id FROM Account WHERE abc'); } catch (QueryException e) { failed = true; }
        Assert.isTrue(failed);
    }

    @IsTest
    static void statusRows() {
        Assert.areEqual('Closed Won', [SELECT ApiName FROM OpportunityStage WHERE IsWon = true].ApiName);
        Assert.isTrue([SELECT COUNT() FROM LeadStatus WHERE IsConverted = true] > 0);
        Assert.areEqual(1, [SELECT COUNT() FROM CaseStatus WHERE IsDefault = true]);
    }

    @IsTest
    static void rescheduledJobWaits() {
        Test.startTest();
        System.schedule('first', '0 0 1 * * ?', new Again());
        Test.stopTest();
        Assert.areEqual(1, runs);
    }

    @IsTest
    static void runtimeEdges() {
        Assert.areEqual('Map<String,Account>', typeOf(new Map<String, Account>()));
        Assert.isFalse(Database.insert(new Account(Name = 'a'.repeat(256)), false).isSuccess());
        try { insert new Account(Name = 'a'.repeat(256)); } catch (DmlException e) {
            try { JSON.serialize(e); Assert.fail('unsupported'); } catch (JSONException j) { Assert.areEqual('Type unsupported in JSON: DmlException', j.getMessage()); }
            try { JSON.serializePretty(e); Assert.fail('unsupported'); } catch (JSONException j) { Assert.areEqual('Type unsupported in JSON: DmlException', j.getMessage()); }
        }
    }

    @IsTest
    static void restContextIsFreshA() {
        Assert.isNull(RestContext.request);
        Assert.isNull(RestContext.response);
        RestContext.request = new RestRequest();
        RestContext.response = new RestResponse();
    }

    @IsTest
    static void restContextIsFreshB() {
        Assert.isNull(RestContext.request);
        Assert.isNull(RestContext.response);
        RestContext.request = new RestRequest();
        RestContext.response = new RestResponse();
    }

    @IsTest
    static void userIteratorInterface() {
        Iterator w = new Walker();
        Assert.isTrue(w.hasNext());
        w = new Done();
        Assert.isFalse(w.hasNext());
    }
}
