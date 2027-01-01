@IsTest
private class CoverageRuntimeCompat2Test {
    public class Origin {
        public Exception e;
        public Origin() { e = new DmlException('x'); }
    }

    public class Hidden {
        public String label;
    }

    @IsTest
    static void mapNullKeys() {
        Map<Id, String> byId = new Map<Id, String>();
        byId.put(null, 'none');
        byId.put(UserInfo.getUserId(), 'me');
        Assert.isTrue(byId.containsKey(null));
        Assert.areEqual('none', byId.get(null));
        Assert.areEqual(2, byId.size());
        Assert.isTrue(byId.keySet().contains(null));
        Assert.isTrue(byId.values().contains('none'));
        Map<Id, String> copy = byId.clone();
        Assert.areEqual('none', copy.get(null));
        Assert.areEqual('none', byId.remove(null));
        Assert.isFalse(byId.containsKey(null));
        Assert.isNull(byId.get(null));
        Id key = null;
        Map<Id, String> literal = new Map<Id, String>{ key => 'a', key => 'b' };
        Assert.areEqual('b', literal.get(null));
        copy.clear();
        Assert.isTrue(copy.isEmpty());
    }

    @IsTest
    static void booleanLiteralText() {
        Assert.areEqual('false', String.valueOf(false));
        Assert.areEqual(false, JSON.deserializeUntyped(String.valueOf(false)));
    }

    @IsTest
    static void recordsCompareByValue() {
        Account a = new Account(Name = 'A', NumberOfEmployees = 2);
        Account b = new Account(Name = 'A', NumberOfEmployees = 2);
        Assert.areEqual(a, b);
        Assert.isTrue(a == b);
        Assert.isTrue(a.equals(b));
        Assert.areEqual(new List<Account>{ a }, new List<Account>{ b });
        Assert.areNotEqual(a, new Account(Name = 'B'));
        List<Account> rows = new List<Account>{ new Account(Name = 'Z'), b };
        rows.sort();
        Assert.areEqual('A', rows[0].Name);
    }

    @IsTest
    static void collectionsAcrossTypes() {
        Set<String> texts = new Set<String>{ 'x' };
        Set<Object> objects = new Set<Object>{ 'x' };
        Assert.isTrue(texts.equals(objects));
        List<String> list1 = new List<String>{ 'x' };
        List<Object> list2 = new List<Object>{ 'x' };
        Assert.isTrue(list1.equals(list2));
        List<SObject> rows = new List<Account>();
        Assert.isInstanceOfType(rows, List<Account>.class);
    }

    @IsTest
    static void invalidFieldAccess() {
        SObject a = new Account();
        Integer failures = 0;
        try { a.get('ChangeEventHeader'); } catch (SObjectException e) { failures++; }
        try { a.get(Contact.LastName); } catch (SObjectException e) { failures++; }
        Assert.areEqual(2, failures);
        Assert.isNull(a.get(Account.Name));
    }

    @IsTest
    static void missingFlowType() {
        Assert.areEqual('Flow.Interview', Flow.Interview.CoverageNoSuchFlow.class.getName());
        Assert.areEqual('see Flow.Interview.MyFlow.class', 'see Flow.Interview.MyFlow.class');
    }

    @IsTest
    static void metadataDescribe() {
        Map<String, Schema.SObjectField> fields = CoverageMeta__mdt.SObjectType.getDescribe().fields.getMap();
        Assert.isTrue(fields.containsKey('DeveloperName'));
        Assert.isTrue(fields.containsKey('MasterLabel'));
    }

    @IsTest
    static void nullRelationships() {
        CoverageNode__c node = new CoverageNode__c();
        Assert.isNull(node.Up__r.Key__c);
        Assert.isNull(node.Up__r.Up__r.Weight__c);
        Assert.isNull(node.Acct__r.Industry);
        Assert.isNull(node.Acct__r.Name);
        Contact c = new Contact();
        Assert.isNull(c.Account.Name);
        Assert.isNull(c.Account);
    }

    @IsTest
    static void unthrownExceptionStack() {
        Exception e = new DmlException('x');
        Assert.isTrue(e.getStackTraceString().startsWith('Class.CoverageRuntimeCompat2Test.unthrownExceptionStack: line '));
        Assert.isTrue(e.getLineNumber() > 0);
        Assert.isTrue(new Origin().e.getStackTraceString().startsWith('Class.CoverageRuntimeCompat2Test.Origin.<init>: line '));
    }

    static String describe(Object value) {
        if (value instanceof Iterable<Object>) {
            Iterable<Object> items = (Iterable<Object>) value;
            String out = '';
            for (Object item : items) out += item;
            return out;
        }
        if (value instanceof String) return 's=' + (String) value;
        return 'v=' + value;
    }

    @IsTest
    static void iterableObjectsAndConcat() {
        Assert.areEqual('ab', describe(new List<String>{ 'a', 'b' }));
        Assert.areEqual('a', describe(new Set<String>{ 'a' }));
        Assert.areEqual('v=null', describe(null));
        Assert.areEqual('s=' + UserInfo.getUserId(), describe(UserInfo.getUserId()));
        Assert.areEqual('v=true', describe(true));
    }

    @IsTest
    static void formulaNeedsGlobalMembers() {
        Boolean failed = false;
        try {
            Formula.builder().withType(Hidden.class).withReturnType(FormulaEval.FormulaReturnType.STRING).withFormula('label').build();
        } catch (FormulaValidationException e) { failed = true; }
        Assert.isTrue(failed);
    }
}
