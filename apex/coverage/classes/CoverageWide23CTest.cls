@IsTest
private class CoverageWide23CTest {
    enum Shade { Red, Green }

    static Object boxed(Object x) { return x; }

    static String read(String json, Type t) {
        try { return JSON.serialize(JSON.deserialize(json, t)); }
        catch (Exception e) { return e.getTypeName() + ': ' + e.getMessage(); }
    }

    static String bad(String kind, String token) {
        return 'System.JSONException: Cannot deserialize instance of ' + kind + ' from ' + token + ' or request may be missing a required field';
    }

    @IsTest
    static void chainedCasts() {
        Assert.areEqual(18, ((String)(Id)'001000000000001').length());
        Assert.areEqual('001000000000001AAAx', (String)(Id)'001000000000001' + 'x');
        Assert.areEqual(1, ((String)(Object)'a').length());
        Assert.areEqual('001000000000001AAA', String.valueOf((Id)(Object)'001000000000001'));
        Assert.areEqual(-5, (Integer)(Decimal)-5);
        Assert.areEqual(5, (Integer)+5);
        Assert.areEqual(5, (Integer)(Decimal)(Object)5.5);
        Datetime stamp = (Datetime)(Date)Date.newInstance(2020, 1, 1);
        Assert.areEqual(0, stamp.hourGmt());
        Object day = Date.newInstance(2020, 1, 1);
        Assert.areEqual('t', day instanceof Datetime?'t':'f');
    }

    @IsTest
    static void datetimeIsNotADate() {
        Datetime stamp = Datetime.newInstanceGmt(2020, 1, 1, 2, 0, 0);
        try { Date d = (Date)stamp; Assert.fail('expected'); }
        catch (TypeException e) { Assert.areEqual('Invalid conversion from runtime type Datetime to Date', e.getMessage()); }
        Datetime none;
        Assert.isNull((Date)none);
    }

    @IsTest
    static void narrowingThroughObject() {
        try { Integer i = (Integer)boxed(5.5); Assert.fail('expected'); }
        catch (TypeException e) { Assert.areEqual('Invalid conversion from runtime type Decimal to Integer', e.getMessage()); }
        try { Long l = (Long)JSON.deserializeUntyped('5.5'); Assert.fail('expected'); }
        catch (TypeException e) { Assert.areEqual('Invalid conversion from runtime type Decimal to Long', e.getMessage()); }
        Map<String, Object> m = (Map<String, Object>)JSON.deserializeUntyped('{"a":5.5,"b":7}');
        try { Integer i = (Integer)m.get('a'); Assert.fail('expected'); }
        catch (TypeException e) { Assert.areEqual('Invalid conversion from runtime type Decimal to Integer', e.getMessage()); }
        Assert.areEqual(7, (Integer)m.get('b'));
        Object o = 1;
        o = 5L;
        try { Integer i = (Integer)o; Assert.fail('expected'); }
        catch (TypeException e) { Assert.areEqual('Invalid conversion from runtime type Long to Integer', e.getMessage()); }
    }

    @IsTest
    static void widenedLists() {
        List<Integer> a = new List<Integer>{ 1, 2 };
        Object o = a;
        List<Double> l = (List<Double>)o;
        Assert.areEqual('(1, 2)', String.valueOf(l));
        Assert.areEqual('[1,2]', JSON.serialize(l));
        Assert.isTrue(l == a);
        l.add(3);
        l.set(0, 9);
        Assert.areEqual('(9, 2, 3)', String.valueOf(a));
        Assert.isTrue(l.contains(9));

        List<Date> days = new List<Date>{ Date.newInstance(2020, 1, 1) };
        List<Datetime> stamps = days;
        Assert.areEqual('["2020-01-01"]', JSON.serialize(stamps));
        days.remove(0);
        Assert.areEqual(0, stamps.size());

        List<Double> reals = new List<Double>{ 1 };
        List<Decimal> decs = reals;
        Assert.areEqual(1, decs[0].scale());
    }

    @IsTest
    static void lazyListCasts() {
        Object o = new List<String>{ '001000000000001', 'x' };
        List<Id> ids = (List<Id>)o;
        Assert.areEqual(2, ids.size());
        Assert.areEqual('(001000000000001, x)', String.valueOf(ids));
        Assert.areEqual('001000000000001AAA', String.valueOf(ids[0]));
        try { Id second = ids[1]; Assert.fail('expected'); }
        catch (StringException e) { Assert.areEqual('Invalid id: x', e.getMessage()); }

        Object rows = new List<SObject>{ new Contact(), new Account() };
        List<Account> accounts = (List<Account>)rows;
        Assert.areEqual('(Contact:{}, Account:{})', String.valueOf(accounts));
        try { Account first = accounts[0]; Assert.fail('expected'); }
        catch (TypeException e) { Assert.areEqual('Invalid conversion from runtime type Contact to Account', e.getMessage()); }
    }

    @IsTest
    static void operators() {
        Id a;
        String u = 'x';
        try { Boolean same = a == u; Assert.fail('expected'); }
        catch (StringException e) { Assert.areEqual('Invalid id: x', e.getMessage()); }

        Time t = Time.newInstance(1, 0, 0, 0);
        Assert.areEqual('01:00:01.000Z', String.valueOf(t + 1000));
        Assert.areEqual('23:00:00.000Z', String.valueOf(t - 7200000));
        Assert.areEqual('anull', 'a' + null);
        Integer five = null ?? 5;
        Assert.areEqual(5, five);
        try { Long q = 7L / 0; Assert.fail('expected'); }
        catch (MathException e) { Assert.areEqual('Divide by 0', e.getMessage()); }
        try { Shade.valueOf(' z'); Assert.fail('expected'); }
        catch (NoSuchElementException e) { Assert.areEqual('No enum value found called z', e.getMessage()); }
    }

    @IsTest
    static void nullOperands() {
        List<Integer> none;
        try { Integer n = none?.size() + 1; Assert.fail('expected'); }
        catch (NullPointerException e) { Assert.isNotNull(e); }
        Assert.isFalse(none?.size() > 1);
        List<Integer> l = new List<Integer>{ 1 };
        Integer i;
        try { Integer n = l[i]; Assert.fail('expected'); }
        catch (ListException e) { Assert.areEqual('Null list index', e.getMessage()); }
        try { l.add(i, 2); Assert.fail('expected'); }
        catch (ListException e) { Assert.areEqual('List index out of bounds: null', e.getMessage()); }
    }

    @IsTest
    static void jsonRecords() {
        String head = '{"attributes":{"type":"Account"';
        Assert.areEqual(head + ',"url":"/services/data/v68.0/sobjects/Account/001000000000001"},"Id":"001000000000001"}', read('{"Id":"001000000000001"}', Account.class));
        Account a = (Account)JSON.deserialize('{"Id":"bad","ParentId":5}', Account.class);
        Assert.areEqual('bad', String.valueOf(a.Id));
        Assert.areEqual('5', String.valueOf(a.ParentId));
        Assert.areEqual(bad('reference', 'START_OBJECT value {') + ' at [line:1, column:2]', read('{"ParentId":{}}', Account.class));
        Assert.areEqual(head + '},"Contacts":{"totalSize":5,"done":false,"records":[]}}', read('{"Contacts":{"totalSize":5}}', Account.class));
        Assert.areEqual('System.JSONException: Invalid field in QueryResult: \'foo\'', read('{"Contacts":{"foo":1}}', Account.class));
        Assert.areEqual(bad('int', 'VALUE_STRING value x') + ' at [Source: N/A; line: -1, column: -1][line:-1, column:-1]',
            read('{"attributes":{"type":"Account"},"NumberOfEmployees":"x"}', SObject.class));
        Assert.areEqual(head + '},"AnnualRevenue":1.2345678E7}', read('{"AnnualRevenue":12345678}', Account.class));
        Assert.areEqual(head + '},"BillingAddress":{"city":"c","country":null,"geocodeAccuracy":null,"latitude":null,"longitude":null,"postalCode":null,"state":null,"street":null}}',
            read('{"BillingAddress":{"city":"c"}}', Account.class));
        Assert.areEqual(bad('base64', 'VALUE_STRING value YWJj') + ' at [line:1, column:2]', read('{"Body":"YWJj"}', Attachment.class));
        Assert.areEqual('{"attributes":{"type":"Attachment"},"Body":{"asByteArray":"YWJj","inputStream":{},"length":3,"maxToKeep":4}}',
            JSON.serialize(new Attachment(Body = Blob.valueOf('abc'))));
        Assert.areEqual('System.JSONException: Cannot parse "25:00:00": Value 25 for hourOfDay must be in the range [0,23]', read('"25:00:00"', Time.class));
        Assert.areEqual(3, JSON.serialize('\u007f').length());
    }
}
