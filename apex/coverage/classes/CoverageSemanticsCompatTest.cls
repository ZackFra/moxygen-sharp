@IsTest
private class CoverageSemanticsCompatTest {
    enum Mode { FAST, SLOW }
    interface Shape {}
    class Other {}
    class Loose {
        public Boolean equals(Object o) { return o instanceof Loose; }
    }

    static String describe(Mode mode, List<String> items, Boolean flag) {
        return 'm=' + mode + ' i=' + items + ' f=' + (flag == false);
    }

    static Object lookup(Map<String, Object> values, String key) { return values.get(key); }

    @IsTest
    static void widensInstanceOf() {
        Object small = 9;
        Object big = 9L;
        Object real = 9.5;
        Object day = Date.today();
        Object text = '001000000000001';
        Object word = 'bob';
        Assert.isTrue(small instanceof Long);
        Assert.isTrue(small instanceof Decimal);
        Assert.isTrue(big instanceof Double);
        Assert.isTrue(real instanceof Double);
        Assert.isFalse(real instanceof Long);
        Assert.isTrue(day instanceof Datetime);
        Datetime moment = (Datetime) day;
        Assert.isNotNull(moment);
        Assert.isTrue(text instanceof Id);
        Id parsed = (Id) text;
        Assert.isNotNull(parsed);
        Assert.isFalse(word instanceof Id);
    }

    @IsTest
    static void concatenatesNullAndBooleans() {
        Assert.areEqual('m=null i=null f=true', describe(null, null, false));
    }

    @IsTest
    static void namesStubsAndNestedCasts() {
        Object stub = Test.createStub(CoverageStubService.class, new CoverageStubRecorder());
        Assert.isTrue(String.valueOf(stub).startsWith('CoverageStubService__sfdc_ApexStub:['), String.valueOf(stub));
        Object other = new Other();
        try {
            Shape s = (Shape) other;
            Assert.fail('expected failure');
        } catch (TypeException e) {
            Assert.areEqual('Invalid conversion from runtime type CoverageSemanticsCompatTest.Other to CoverageSemanticsCompatTest.Shape', e.getMessage());
        }
        Assert.areEqual('Database.SaveResult', Database.SaveResult.class.getName());
    }

    @IsTest
    static void describeMapsAndJson() {
        Map<String, Schema.SObjectField> fields = Account.SObjectType.getDescribe().fields.getMap();
        Assert.isTrue(new Set<String>(fields.keySet()).contains('name'));
        Assert.isNotNull(lookup(fields, 'Name'));
        Assert.areEqual('{"Name":1}', JSON.serialize(new Map<Schema.SObjectField, Object>{ Account.Name => 1 }));
        try {
            JSON.serialize(Account.Name);
            Assert.fail('expected failure');
        } catch (JSONException e) {
            Assert.areEqual('Apex Type unsupported in JSON: Schema.SObjectField', e.getMessage());
        }
        Assert.areEqual('Hot', Account.Rating.getDescribe().getPicklistValues()[0].getValue());
        SObject row = (SObject) JSON.deserialize('{"attributes":{"type":"Account"},"NumberOfEmployees":"7"}', SObject.class);
        Assert.areEqual(7, row.get('NumberOfEmployees'));
    }

    @IsTest
    static void emptyCollections() {
        Assert.isNull(new List<SObject>().getSObjectType());
        Assert.areEqual(0, new Account().Opportunities.size());
        TriggerOperation op = Trigger.operationType;
        Assert.isNull(op);
        Assert.isTrue(Trigger.operationType == null);
        Assert.isFalse(Trigger.operationType != null && op == null);
        Assert.areEqual(2, new Set<Loose>{ new Loose(), new Loose() }.size());
    }

    @IsTest
    static void dynamicQueries() {
        insert new List<Account>{ new Account(Name = 'One', NumberOfEmployees = 1000), new Account(Name = 'Two') };
        List<SObject> rows = Database.query('SELECT COUNT(Id) total FROM Account');
        List<AggregateResult> totals = (List<AggregateResult>) rows;
        Assert.areEqual(2, totals[0].get('total'));
        List<SObject> none = Database.query('SELECT COUNT(Id) total FROM Contact');
        Assert.areEqual(1, ((List<AggregateResult>) none).size());
        Map<String, Object> binds = new Map<String, Object>{ 'names' => new List<String>{ 'One%', 'Three' } };
        List<SObject> rest = Database.queryWithBinds('SELECT Name FROM Account WHERE (NOT Name LIKE :names)', binds, AccessLevel.SYSTEM_MODE);
        Assert.areEqual(1, rest.size());
        SObject formatted = Database.query('SELECT FORMAT(NumberOfEmployees) shown FROM Account WHERE Name LIKE \'One%\'')[0];
        Assert.areEqual('1,000', formatted.get('shown'));
        Assert.areEqual(1, Database.query('SELECT toLabel(Industry) FROM Account WHERE Name LIKE \'One%\'').size());
    }
}
