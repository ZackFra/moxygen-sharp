@IsTest
private class CoverageWide13ATest {
    static String log = '';
    static Integer trace(String s) { log += s + ' '; return log.length(); }

    virtual class Base {
        Integer a = trace('af');
        public Base() { trace('ac'); }
    }
    virtual class Mid extends Base {
        Integer m = trace('mf');
        { trace('mi'); }
        Integer n = m;
        public Mid() { this(1); trace('mc'); }
        public Mid(Integer i) { trace('mc2'); }
    }
    class Leaf extends Mid {
        Integer l = trace('lf');
        public Leaf() { trace('lc'); }
    }
    class Plain extends Mid { Integer p = trace('pf'); }

    enum Kind { ONE, TWO }
    class Doc {
        Integer i;
        Boolean b;
        String s;
        Date d;
        Id key;
        Kind k;
        List<Integer> items;
        Doc child;
        transient Integer hidden = 1;
    }
    virtual class Parent { Integer x = 1; }
    class Child extends Parent { Integer x = 3; }
    class Loop { Loop self; Loop() { self = this; } }
    class Typed { Type t = Typed.class; }
    @JsonAccess(serializable = 'samePackage') class Locked { Integer a = 1; }

    class MyException extends Exception {}
    static Integer prop { get { throw new MyException('p'); } }

    static String read(String body) {
        try { return JSON.serialize(JSON.deserialize(body, Doc.class), true); }
        catch (JSONException e) { return e.getMessage(); }
    }

    @IsTest static void initOrder() {
        log = '';
        new Leaf();
        Assert.areEqual('lf mf mi af ac mc2 mc lc ', log);
        log = '';
        new Plain();
        Assert.areEqual('mf mi af ac mc2 mc pf ', log);
    }

    @IsTest static void userModeErrors() {
        User u = new User(LastName = 'W13', Alias = 'w13a', Email = 'w13a@example.com', Username = 'w13a@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Minimum Access - Salesforce'].Id);
        insert u;
        System.runAs(u) {
            try { Database.query('SELECT Id FROM Profile LIMIT 1', AccessLevel.USER_MODE); Assert.fail('denied'); }
            catch (QueryException e) { Assert.areEqual('sObject type \'Profile\' is not supported.', e.getMessage()); }
            try { Database.countQuery('SELECT COUNT() FROM Account', AccessLevel.USER_MODE); Assert.fail('denied'); }
            catch (QueryException e) { Assert.isTrue(e.getMessage().startsWith('sObject type \'Account\' is not supported. If you')); }
            try { Integer c = [SELECT COUNT() FROM Account WITH USER_MODE]; Assert.fail('denied'); }
            catch (SecurityException e) { Assert.areEqual('Access to entity \'Account\' denied', e.getMessage()); }
        }
    }

    @IsTest static void userRequiredFields() {
        Database.SaveResult r = Database.insert(new User(LastName = 'q'), false);
        Assert.areEqual(1, r.getErrors().size());
        Assert.areEqual('Required fields are missing: [Username, Email, Alias, TimeZoneSidKey, LocaleSidKey, EmailEncodingKey, ProfileId, LanguageLocaleKey]', r.getErrors()[0].getMessage());
        Assert.areEqual(8, r.getErrors()[0].getFields().size());
    }

    @IsTest static void serialization() {
        Assert.areEqual('{"x":1,"x":3}', JSON.serialize(new Child()));
        try { JSON.serialize(new Loop()); Assert.fail('cycle'); }
        catch (JSONException e) { Assert.areEqual('Cycle detected. Multiple references to Loop:[self=(already output)]', e.getMessage()); }
        try { JSON.serialize(new Typed()); Assert.fail('type'); }
        catch (JSONException e) { Assert.isTrue(e.getMessage().startsWith('Type unsupported in JSON')); }
        try { JSON.serialize(new Locked()); Assert.fail('locked'); }
        catch (JSONException e) { Assert.areEqual('Type cannot be serialized', e.getMessage()); }
    }

    @IsTest static void deserialization() {
        Assert.isNull(((Doc) JSON.deserialize('{"hidden":5}', Doc.class)).hidden);
        try { JSON.deserializeStrict('{"hidden":5}', Doc.class); Assert.fail('strict'); }
        catch (JSONException e) { Assert.areEqual('Field is not deserializable: CoverageWide13ATest.Doc.hidden', e.getMessage()); }
        Assert.areEqual('Malformed JSON: Expected \'{\' at the beginning of object', read('[]'));
        Assert.areEqual('For input string: "5.7" at [line:1, column:2]', read('{"i":5.7}'));
        Assert.areEqual('For input string: "2.5" at [line:1, column:12]', read('{"items":[1,2.5]}'));
        Assert.areEqual('Illegal value for primitive', read('{"s":[]}'));
        Assert.areEqual('{"s":"true"}', read('{"s":true}'));
        Assert.areEqual('Illegal value for boolean: true at [line:1, column:12]', read('{"b":"true"}'));
        Assert.areEqual('{"d":"0005-01-01"}', read('{"d":5}'));
        Assert.areEqual('Invalid format: "x" at [line:1, column:2]', read('{"d":"x"}'));
        Assert.areEqual('bad id x at [line:1, column:11]', read('{"key":"x"}'));
        Assert.areEqual('The type CoverageWide13ATest.Kind does not have an enum value 1 at [line:1, column:2]', read('{"k":1}'));
        Assert.areEqual('Expected List<Integer> but found null at [line:1, column:2]', read('{"items":5}'));
        Assert.areEqual('Expected CoverageWide13ATest.Doc but found "x" at [line:1, column:2]', read('{"child":"x"}'));
    }

    @IsTest static void exceptions() {
        MyException a = new MyException('a');
        MyException b = new MyException('b', a);
        Assert.areEqual('MyException:[]: a', a.toString());
        Assert.isTrue(b.getStackTraceString().contains('\nCaused by\n'));
        try { b.initCause(new MyException('c')); Assert.fail('cause'); }
        catch (TypeException e) { Assert.areEqual('Cause has already been set', e.getMessage()); }
        a.setMessage(null);
        Assert.isNull(a.getMessage());
        try { Integer v = prop; Assert.fail('prop'); }
        catch (MyException e) { Assert.isTrue(e.getStackTraceString().startsWith('Class.CoverageWide13ATest.__sfdc_prop:')); }
        try { List<Integer> l = new List<Integer>(-1); Assert.fail('size'); }
        catch (ListException e) { Assert.areEqual('Invalid initial list size: -1', e.getMessage()); }
    }

    @IsTest static void strings() {
        Assert.areEqual(3, 'abc'.indexOf('', 9));
        Assert.areEqual('abc', 'abc'.remove(''));
        Assert.areEqual('a&b', '<b>a&amp;b</b>'.stripHtmlTags());
        Assert.areEqual('SS', 'ß'.toUpperCase());
        Assert.isFalse(String.isBlank('\u00A0'));
        Assert.areEqual('2020-01-02 00:00:00', String.format('{0}', new List<Object>{ Date.newInstance(2020, 1, 2) }));
        try { 'abc'.charAt(5); Assert.fail('charAt'); }
        catch (StringException e) { Assert.areEqual('Specified index is invalid.', e.getMessage()); }
        try { 'abc'.replaceAll('b', '$9'); Assert.fail('group'); }
        catch (StringException e) { Assert.areEqual('Index out of Bounds: No group 9', e.getMessage()); }
        try { 'abc'.contains(null); Assert.fail('null'); }
        catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); }
        try { String.format('{0', new List<Object>{ 'a' }); Assert.fail('brace'); }
        catch (StringException e) { Assert.areEqual('Unmatched \'{\' braces in message "{0"', e.getMessage()); }
    }

    @IsTest static void dates() {
        Assert.areEqual(28, Date.daysInMonth(2020, 14));
        Assert.isTrue(Date.isLeapYear(1500));
        Assert.areEqual('1 2021', Datetime.newInstanceGmt(2020, 12, 31, 13, 5, 9).formatGmt('w Y'));
        try { Date.parse('2020-01-02'); Assert.fail('parse'); }
        catch (TypeException e) { Assert.areEqual('Invalid date: 2020-01-02', e.getMessage()); }
        try { Date.today().isSameDay(null); Assert.fail('null'); }
        catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); }
    }
}
