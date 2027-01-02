@IsTest
private class CoverageWide5CTest {
    class Picker extends VisualEditor.DynamicPicklist {
        public override VisualEditor.DataRow getDefaultValue() { return new VisualEditor.DataRow('A', 'a'); }
        public override VisualEditor.DynamicPickListRows getValues() { return new VisualEditor.DynamicPickListRows(); }
        public override Boolean isValid(Object value) { return value == 'a'; }
    }

    class Named {
        public override String ToString() { return 'named'; }
    }

    class Clock {
        private Datetime now;
        public Datetime now() { return now != null ? now : Datetime.now(); }
    }

    abstract class Job implements Database.Batchable<SObject> {
        public Database.QueryLocator start(Database.BatchableContext context) { return Database.getQueryLocator('SELECT Id FROM Account'); }
        public void execute(Database.BatchableContext context, List<SObject> scope) { }
        public void finish(Database.BatchableContext context) { }
    }

    class MyJob extends Job { }

    static List<Object> save(List<Account> records) {
        return Database.insert(records, new Database.DMLOptions(), AccessLevel.SYSTEM_MODE);
    }

    static String describeName(Schema.DescribeSObjectResult d) { return d.getName(); }
    static String fieldName(Schema.SObjectField f) { return f.getDescribe().getName(); }
    interface Coded { System.StatusCode code(); }
    class Err implements Coded { public System.StatusCode code() { return System.StatusCode.REQUIRED_FIELD_MISSING; } }

    class Outcome {
        Boolean isSuccess;
        Outcome isSuccess(Boolean value) { isSuccess = value; return this; }
        Boolean ok() { return isSuccess; }
    }
    static Outcome outcome(Database.SaveResult r) { return new Outcome().isSuccess(r.isSuccess()); }

    static Object lookup(String key) { return key; }

    @IsTest
    static void conversions() {
        List<Object> results = save(new List<Account>{ new Account(Name = 'Wide5C') });
        Assert.areEqual(1, results.size());
        Assert.areEqual('Account', describeName(Schema.sObjectType.Account));
        Assert.areEqual('SobjectType', fieldName(Schema.RecordType.SObjectType));
        Assert.areEqual('Id', fieldName(Task.Fields.Id));
        Database.QueryLocator locator = new MyJob().start(null);
        Assert.isNotNull(locator);
        Map<String, Integer> steps = new Map<String, Integer>{ '(' => 1 };
        String c = '(';
        Integer nesting = 0;
        nesting += steps.containsKey(c) ? steps.get(c) : 0;
        Assert.areEqual(1, nesting);
        Long u = -1L;
        List<Integer> codes = new List<Integer>();
        codes.add((Integer) (u < 0 ? u + 65536 : u));
        Assert.areEqual(65535, codes[0]);
    }

    @IsTest
    static void sourceForms() {
        List<String> options = new List<String>{ 'back', 'fwd' };
        String policy = 'forward';
        Assert.areEqual('fwd', options[policy == 'forward' ? 1 : 0]);
        Set<Integer> statusCodes = new Set<Integer>{ 200 };
        Map<Integer, Set<Integer>> byCode = new Map<Integer, Set<Integer>>{ 1 => statusCodes };
        Assert.areEqual(1, byCode.size());
        Boolean bypass = true;
        AccessLevel accessLevel = bypass ? AccessLevel.SYSTEM_MODE : AccessLevel.USER_MODE;
        Assert.areEqual(AccessLevel.SYSTEM_MODE, accessLevel);
        String name = 'x';
        Assert.isTrue((lookup(name) instanceof String));
        Assert.areEqual('named', new Named().toString());
        Assert.isNotNull(new Clock().now());
        BusinessHours hours = [SELECT Id FROM BusinessHours WHERE IsDefault = true];
        Datetime start = Datetime.newInstanceGmt(2026, 1, 7, 10, 0, 0);
        Assert.areEqual(BusinessHours.addGmt(hours.Id, start, 1000L), System.BusinessHours.addGmt(hours.Id, start, 1000L));
    }

    @IsTest
    static void platformApis() {
        VisualEditor.DynamicPicklist picker = new Picker();
        Assert.isTrue(picker.isValid('a'));
        Assert.isFalse(picker.isValid('b'));
        Invocable.Action standard = Invocable.Action.createStandardAction('chatterPost');
        Assert.isTrue(standard.isStandard());
        Assert.isNull(standard.getName());
        Assert.isNull(standard.getNamespace());
        Invocable.Action custom = Invocable.Action.createCustomAction('apex', 'ns', 'Foo');
        Assert.isFalse(custom.isStandard());
        Assert.areEqual('ns', custom.getNamespace());
        List<Messaging.SingleEmailMessage> none = null;
        try {
            Messaging.sendEmail(none, true);
            Assert.fail('expected failure');
        } catch (IllegalArgumentException e) {
            Assert.areEqual('null is not a valid list.', e.getMessage());
        }
        Assert.areEqual(0, Messaging.sendEmailMessage(new List<Id>(), true).size());
        List<Id> missing = new List<Id>{ '02s000000000001' };
        Assert.isFalse(Messaging.sendEmailMessage(missing, false)[0].isSuccess());
        try {
            Messaging.sendEmailMessage(missing, true);
            Assert.fail('expected failure');
        } catch (EmailException e) {
            Assert.isNotNull(e.getMessage());
        }
    }

    @IsTest
    static void javaRegex() {
        try {
            Pattern.compile('[');
            Assert.fail('expected failure');
        } catch (StringException e) {
            Assert.isTrue(e.getMessage().startsWith('Invalid regex'));
        }
        Assert.isTrue(Pattern.matches('(?iu)[ks]', 'K'));
        Assert.isTrue(Pattern.matches('(?:(?:a|b))*+c', 'abc'));
        Assert.isFalse(Pattern.matches('a*+a', 'aaa'));
        Assert.isFalse(Pattern.matches('a{1,3}+a', 'aaa'));
        Assert.isTrue(Pattern.matches('[a-c]++\\d?+', 'ab1'));
    }

    @IsTest
    static void runtimeValues() {
        Coded coded = new Err();
        Assert.areEqual(System.StatusCode.REQUIRED_FIELD_MISSING, coded.code());
        Assert.isTrue(outcome(Database.insert(new Account(Name = 'Wide5C2'))).ok());
        Integer rows = 0;
        for (AggregateResult r : Database.query('SELECT COUNT(Id) c FROM Account')) {
            Assert.areEqual(1, r.get('c'));
            rows++;
        }
        Assert.areEqual(1, rows);
        Assert.areEqual(1, Database.query('SELECT Id, (SELECT Id FROM Contacts ) FROM Account').size());
        Decimal d = 61.5;
        Assert.areEqual('1', String.valueOf(Math.floor(d / 60)));
        Assert.areEqual('2', String.valueOf(Math.ceil(d / 60)));
        Object input = new Set<String>{ 'A' };
        try {
            Object converted = (List<Object>) input;
            Assert.fail('expected failure');
        } catch (TypeException e) {
            Assert.isTrue(e.getMessage().contains('Set<String>'));
        }
    }

    @IsTest
    static void dmlAccounting() {
        Account a = new Account(Name = 'a');
        Account b = new Account(Name = 'b');
        insert new List<Account>{ a, b };
        Integer before = Limits.getDmlStatements();
        Integer rows = Limits.getDmlRows();
        Database.merge(a, b);
        Assert.areEqual(before + 1, Limits.getDmlStatements());
        Assert.areEqual(rows + 1, Limits.getDmlRows());
        Savepoint sp = Database.setSavepoint();
        Database.releaseSavepoint(sp);
        Assert.areEqual(before + 3, Limits.getDmlStatements());
        a.Name = '';
        Database.SaveResult r = Database.update(a, false);
        Assert.isFalse(r.isSuccess());
        Assert.areEqual(a.Id, r.getId());
    }
}
