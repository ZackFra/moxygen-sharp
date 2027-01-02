@IsTest
private class CoverageWide22CTest {
    enum Shade { Red, Green }
    virtual class Base {}
    class Child extends Base {}
    class Holder { public Integer i; public Account a; }

    static String read(String json, Type t) {
        try { return JSON.serialize(JSON.deserialize(json, t)); }
        catch (Exception e) { return e.getTypeName() + ': ' + e.getMessage(); }
    }

    static String bad(String kind, String token) {
        return 'System.JSONException: Cannot deserialize instance of ' + kind + ' from ' + token + ' or request may be missing a required field';
    }

    @IsTest
    static void decimalScaleInCollections() {
        List<Decimal> l = new List<Decimal>{ 1.0, 2 };
        Assert.isTrue(l.contains(1.0));
        Assert.isFalse(l.contains(1.00));
        Assert.isFalse(l.contains(2));
        Assert.areEqual(-1, l.indexOf(2.0));
        Assert.isFalse(l == new List<Decimal>{ 1.00, 2 });
        Assert.isFalse(new List<Long>{ 2 }.contains(2));

        Set<Decimal> s = new Set<Decimal>{ 1.0, 1.00 };
        Assert.areEqual(2, s.size());
        Assert.areEqual('{1.0}', String.valueOf(s));
        Assert.isFalse(s.contains(1.000));
        Assert.isTrue(s.clone().contains(1.00));

        Map<Decimal, String> m = new Map<Decimal, String>{ 1.0 => 'a', 1.00 => 'b' };
        Assert.areEqual(2, m.size());
        Assert.areEqual('b', m.get(1.00));
        Assert.areEqual('{1.0=a}', String.valueOf(m));
        Assert.isFalse(new Map<String, Decimal>{ 'a' => 1.0 }.equals(new Map<String, Decimal>{ 'a' => 1.00 }));
    }

    @IsTest
    static void nullDivideArguments() {
        Decimal d = 1.5;
        Decimal x;
        Integer n;
        String seen = '';
        try { d.divide(x, 2); } catch (NullPointerException e) { seen += e.getMessage(); }
        try { d.divide(2, n); } catch (NullPointerException e) { seen += e.getMessage(); }
        try { d.divide(null, 2); } catch (NullPointerException e) { seen += e.getMessage(); }
        try { x.divide(x, 2); } catch (NullPointerException e) { seen += e.getMessage(); }
        Assert.areEqual('Argument cannot be null.Argument cannot be null.Argument cannot be null.Attempt to de-reference a null object', seen);
    }

    @IsTest
    static void recordFieldsCoerce() {
        Account a = (Account) JSON.deserialize('{"Name":5,"NumberOfEmployees":5.7,"AnnualRevenue":100,"IsDeleted":"true","CreatedDate":"2020-01-02"}', Account.class);
        Assert.areEqual('5', a.Name);
        Assert.areEqual(5, a.NumberOfEmployees);
        Assert.areEqual('100.0', String.valueOf(a.AnnualRevenue));
        Assert.isTrue(a.IsDeleted);
        Assert.areEqual(Datetime.newInstanceGmt(2020, 1, 2, 0, 0, 0), a.CreatedDate);
        Opportunity o = (Opportunity) JSON.deserialize('{"CloseDate":1577923200000}', Opportunity.class);
        Assert.areEqual(Date.newInstance(2020, 1, 2), o.CloseDate);
        Event e = new Event(ActivityDateTime = Datetime.newInstanceGmt(2020, 1, 2, 3, 4, 5));
        Assert.areEqual('{"attributes":{"type":"Event"},"ActivityDateTime":"2020-01-02T03:04:05.000+0000"}', JSON.serialize(e));
    }

    @IsTest
    static void recordFieldErrors() {
        Assert.areEqual(bad('string', 'START_OBJECT value {') + ' at [line:1, column:2]', read('{"Name":{}}', Account.class));
        Assert.areEqual('System.JSONException: Cannot deserialize instance of int from START_ARRAY value [line:1, column:2]', read('{"NumberOfEmployees":[]}', Account.class));
        Assert.areEqual(bad('boolean', 'VALUE_STRING value x') + ' at [line:1, column:12]', read('{"Name":"a","IsDeleted":"x"}', Account.class));
        Assert.areEqual(bad('datetime', 'VALUE_STRING value x') + ' at [line:1, column:2]', read('{"CreatedDate":"x"}', Account.class));
        Assert.areEqual(bad('date', 'VALUE_STRING value 2020-01-02T10:00:00Z'), read('{"CloseDate":"2020-01-02T10:00:00Z"}', Opportunity.class));
        Assert.areEqual('System.JSONException: QueryResult must start with \'{\'', read('{"Contacts":[]}', Account.class));
        Assert.areEqual('System.JSONException: The value provided for foreign key reference Parent is not a nested SObject', read('{"Parent":"x"}', Account.class));
        Assert.areEqual('System.JSONException: Value does not match expected type.', read('{"attributes":"x"}', Account.class));
        Assert.isTrue(read('[]', Account.class).startsWith('System.JSONException: Json Deserialization failed on token \'null\''));
        Assert.isTrue(read('{"a":"x"}', Holder.class).startsWith('System.JSONException: Json Deserialization failed on token \'a\''));
    }

    @IsTest
    static void collectionJson() {
        Assert.areEqual('System.JSONException: Expected CoverageWide22CTest.Holder but found null at [line:1, column:4]', read('[{},null]', List<Holder>.class));
        Assert.areEqual('System.JSONException: Expected List<String> but found null at [line:1, column:2]', read('{"a":null}', Map<String, List<String>>.class));
        Assert.areEqual('[null]', read('[null]', List<String>.class));
        Assert.areEqual('System.StringException: Unrecognized base64 character: !', read('"!!"', Blob.class));
        String seen;
        try { JSON.serialize(new Map<String, Integer>{ null => 1 }); } catch (JSONException e) { seen = e.getMessage(); }
        Assert.areEqual('Unable to serialize a map with a null key.', seen);
    }

    @IsTest
    static void languageChecks() {
        List<Shade> copy = Shade.values().clone();
        copy.add(Shade.Red);
        Assert.areEqual(3, copy.size());
        Assert.areEqual(2, Shade.values().size());
        Shade none;
        String seen = '';
        try { none.toString(); } catch (NullPointerException e) { seen += 'a'; }
        Map<String, Boolean> flags;
        try { if (flags?.get('a')) { seen += 'x'; } } catch (NullPointerException e) { seen += 'b'; }
        Assert.areEqual('ab', seen);
        Object kids = new List<Child>();
        Assert.isTrue(kids instanceof Iterable<Base>);
        Object rows = new List<Account>();
        Assert.isTrue(rows instanceof Iterable<SObject>);
        Object days = new List<Date>{ Date.newInstance(2020, 1, 1) };
        Assert.areEqual(1, ((List<Datetime>) days).size());
    }
}
