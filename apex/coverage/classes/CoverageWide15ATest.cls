@IsTest
private class CoverageWide15ATest {
    static String log = '';
    static Integer trace(String s) { log += s + ' '; return 1; }

    virtual class Base {
        Integer a = trace('af');
        public Base(Integer i) { trace('ac'); }
    }
    virtual class Mid extends Base {
        Integer m = trace('mf');
        public Mid() { super(trace('s')); trace('mc'); }
        public Mid(Integer i) { this(); }
    }
    class Leaf extends Mid {
        { trace('li'); }
        public Leaf() { trace('lc'); }
    }
    class Late extends Mid { Integer l = trace('lf'); }
    class Failing extends Base {
        Integer f = trace('ff');
        public Failing() { super(Integer.valueOf('x')); }
    }
    class Doc { Id key; List<Id> keys; Integer n; }

    static String err(String text, Type t) {
        try {
            if (t == null) JSON.deserializeUntyped(text); else JSON.deserialize(text, t);
        } catch (JSONException e) { return e.getMessage(); }
        return 'ok';
    }

    @IsTest
    static void initializersRunBeforeSuperArguments() {
        new Mid();
        Assert.areEqual('mf s af ac mc ', log);
        log = '';
        new Mid(2);
        Assert.areEqual('mf s af ac mc ', log);
        log = '';
        Leaf leaf = new Leaf();
        Assert.areEqual('li mf s af ac mc lc ', log);
        Assert.areEqual(1, leaf.m);
        log = '';
        new Late();
        Assert.areEqual('mf s af ac mc lf ', log);
        log = '';
        try { new Failing(); } catch (Exception e) { }
        Assert.areEqual('ff ', log);
        log = '';
        new Base(1);
        Assert.areEqual('af ac ', log);
    }

    @IsTest
    static void negativeScale() {
        Decimal d = Decimal.valueOf('1e3');
        Assert.areEqual('1E+3', String.valueOf(d));
        Assert.areEqual('x1E+3', 'x' + d);
        Assert.areEqual('1000', d.toPlainString());
        Assert.areEqual(-3, d.scale());
        Assert.areEqual(1, d.precision());
        Assert.isTrue(d == 1000);
        Assert.areEqual('1E+3', JSON.serialize(d));
        Assert.areEqual('(1E+3)', String.valueOf(new List<Decimal>{ d }));
        Assert.areEqual('2E+3', String.valueOf(d * 2));
        Assert.areEqual('5E+2', String.valueOf(d / 2));
        Assert.areEqual('1001', String.valueOf(d + 1));
        Assert.areEqual('-1E+3', String.valueOf(-d));
        Assert.areEqual('1.2E+3', String.valueOf(Decimal.valueOf('1200.00').stripTrailingZeros()));
        Assert.areEqual('2E+2', String.valueOf(Decimal.valueOf('150').setScale(-2)));
        Assert.areEqual('1.7E+2', String.valueOf(Decimal.valueOf('1200.00').divide(7, -1)));
        d *= 3;
        Assert.areEqual('3E+3', d.toString());
        Assert.areEqual('[1E+3,1E-7]', JSON.serialize(JSON.deserializeUntyped('[1e3,0.0000001]')));
        Assert.areEqual('[1.5E+3]', JSON.serialize(JSON.deserialize('["1.5e3"]', List<Decimal>.class)));
        try { d.setScale(40); Assert.fail('expected'); } catch (MathException e) { Assert.areEqual('Invalid scale: 40', e.getMessage()); }
    }

    @IsTest
    static void emptyId() {
        Doc doc = (Doc) JSON.deserialize('{"key":"","keys":[""]}', Doc.class);
        Assert.isNotNull(doc.key);
        Assert.isTrue(String.isBlank(doc.key));
        Assert.areEqual('{"n":null,"keys":[""],"key":""}', JSON.serialize(doc));
        Assert.areEqual('""', JSON.serialize(JSON.deserialize('""', Id.class)));
        try { doc.key.getSObjectType(); Assert.fail('expected'); } catch (SObjectException e) { Assert.areEqual('Cannot locate Apex Type for ID:', e.getMessage().trim()); }
    }

    @IsTest
    static void truncatedJson() {
        Assert.areEqual('Unexpected end-of-input: expected close marker for OBJECT (from [line:1, column:19]', err('{"a":1', null));
        Assert.areEqual('Unexpected end-of-input within/between OBJECT entries at [line:1, column:15]', err('{"a":1,', null));
        Assert.areEqual('Unexpected end-of-input: expected close marker for ARRAY (from [line:1, column:3]', err('[', null));
        Assert.areEqual('Unexpected end-of-input: was expecting closing \'"\' for name at [line:1, column:7]', err('{"a', null));
        Assert.areEqual('Unexpected end-of-input in a value at [line:1, column:15]', err('{"a":tr', null));
        Assert.areEqual('For input string: "x" at [line:1, column:2]', err('{"n":"x"', Doc.class));
    }

    @IsTest
    static void coercion() {
        Assert.areEqual(5, JSON.deserialize('5.7', Integer.class));
        Assert.isNull(JSON.deserialize('""', Integer.class));
        Assert.areEqual('true', JSON.deserialize('true', String.class));
        Assert.areEqual('Value does not match expected type at [line:1, column:1]', err('"x"', Integer.class));
        Assert.areEqual('Can not deserialize: unexpected array at [line:1, column:1]', err('true', Integer.class));
        Assert.areEqual('Invalid format: "x"', err('"x"', Date.class));
        Assert.areEqual('bad id x at [line:1, column:4]', err('"x"', Id.class));
        Assert.areEqual('For input string: "2.5" at [line:1, column:3]', err('[1,2.5]', List<Integer>.class));
        Assert.areEqual('For input string: "2.5" at [line:1, column:7]', err('{"a":1,"b":2.5}', Map<String, Integer>.class));
        Assert.areEqual('Illegal value for boolean: true at [line:1, column:8]', err('["true"]', List<Boolean>.class));
        Assert.areEqual('Illegal value for primitive', err('[[]]', List<String>.class));
        Assert.areEqual('["1e3","true"]', JSON.serialize(JSON.deserialize('[1e3,true]', List<String>.class)));
        Assert.areEqual('Malformed JSON: Expected \'[\' at the beginning of List/Set', err('"5"', List<Integer>.class));
    }
}
