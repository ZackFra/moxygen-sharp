@IsTest
private class CoverageOrgCTest {
    @IsTest
    static void numbers() {
        Assert.areEqual(7, (123.4500).precision());
        Assert.areEqual(3, (0.00120).precision());
        Assert.areEqual(1, (0.00).precision());
        String failure;
        try { Decimal.valueOf(2).pow(-2); } catch (MathException e) { failure = e.getMessage(); }
        Assert.areEqual('Exponent is out of range', failure);
        Assert.areEqual('1E-7', String.valueOf(0.0000001));
        Assert.areEqual('x1E-7', 'x' + 0.0000001);
        Double x = 2.5;
        Double y = 2;
        Assert.areEqual('5.0', String.valueOf(x * y));
        Assert.areEqual('-1.0', String.valueOf(Math.signum(-3.5)));
        Assert.areEqual('1.0', '' + Math.signum(2.50));
        Assert.areEqual(3, Integer.valueOf(3.99));
        Assert.areEqual(-3, Integer.valueOf(-3.99));
    }

    @IsTest
    static void strings() {
        Assert.areEqual('3/5/2024', Date.newInstance(2024, 3, 5).format());
        Assert.areEqual('a\'b\\"c', 'a\'b"c'.escapeJava());
        Assert.areEqual('\\u00E9', 'é'.escapeJava());
        Assert.areEqual('&lt;a&amp;&apos;&gt;', '<a&\'>'.escapeXml());
        Assert.areEqual('<a&\'>', '<a&\'>'.escapeXml().unescapeXml());
        Assert.areEqual(1, '\u0001x\u001f'.trim().length());
        Assert.areEqual(2, '\u00a0x'.trim().length());
    }

    @IsTest
    static void collections() {
        Assert.areEqual('(null, 2023-01-02 00:00:00)', String.valueOf(new List<Date>{null, Date.newInstance(2023, 1, 2)}));
        List<Integer> l = new List<Integer>();
        for (Integer i = 0; i < 10; i++) l.add(i);
        Assert.areEqual('(0, 1, 2, 3, 4, 5, 6, 7, 8, 9)', l.toString());
        l.add(10);
        Assert.areEqual('(0, 1, 2, 3, 4, 5, 6, 7, 8, 9, ...)', String.valueOf(l));
        Assert.areEqual('{0, 1, 2, 3, 4, 5, 6, 7, 8, 9, ...}', String.valueOf(new Set<Integer>(l)));
        String failure;
        try { l.add(50, 1); } catch (ListException e) { failure = e.getMessage(); }
        Assert.areEqual('List index out of bounds: 50', failure);
    }

    @IsTest
    static void jsonAndEncoding() {
        Assert.areEqual(12, JSON.deserialize('12.7', Integer.class));
        String failure;
        try { JSON.deserializeUntyped(''); } catch (JSONException e) { failure = e.getMessage(); }
        Assert.areEqual('no content to map to Object due to end of input', failure);
        try { JSON.deserialize('', Account.class); } catch (JSONException e) { failure = e.getMessage(); }
        Assert.areEqual('No content to map to Object due to end of input', failure);
        try { Crypto.generateDigest('NOPE', Blob.valueOf('abc')); } catch (SecurityException e) { failure = e.getMessage(); }
        Assert.areEqual('NOPE MessageDigest not available', failure);
        try { EncodingUtil.convertFromHex('0g'); } catch (InvalidParameterValueException e) { failure = e.getMessage(); }
        Assert.areEqual('Illegal hexadecimal character g at index 1', failure);
        try { EncodingUtil.convertFromHex('abc'); } catch (InvalidParameterValueException e) { failure = e.getMessage(); }
        Assert.areEqual('input string must be an even number of characters long, but was 3', failure);
    }

    @IsTest
    static void regexes() {
        Assert.areEqual('\\Qa.b\\E', Pattern.quote('a.b'));
        Assert.areEqual('\\Qa\\E\\\\E\\Qb\\E', Pattern.quote('a\\Eb'));
        Assert.isTrue(Pattern.matches(Pattern.quote('a\\Eb'), 'a\\Eb'));
        Assert.isTrue(Pattern.matches('[\\Qa-c\\E]+', 'a-c'));
        Assert.isFalse(Pattern.matches('[\\Qa-c\\E]', 'b'));
        Assert.isTrue(Pattern.matches('\\Qab', 'ab'));
        Assert.areEqual('a-b', 'a.b'.replaceAll(Pattern.quote('.'), '-'));
        Matcher a = Pattern.compile('a*').matcher('aaa'); a.matches();
        Matcher b = Pattern.compile('a+').matcher('baaa'); b.find();
        Matcher c = Pattern.compile('x').matcher('abc'); c.find();
        Matcher d = Pattern.compile('a').matcher('abc'); d.find();
        Matcher e = Pattern.compile('a$').matcher('a'); e.find();
        Matcher f = Pattern.compile('a').matcher('a'); f.find();
        Matcher g = Pattern.compile('a*').matcher('baaac'); g.matches();
        Assert.areEqual('true true true false true false false', a.hitEnd() + ' ' + b.hitEnd() + ' ' + c.hitEnd() + ' ' + d.hitEnd() + ' ' + e.requireEnd() + ' ' + f.hitEnd() + ' ' + g.hitEnd());
        String failure;
        try { c.group(); } catch (StringException ex) { failure = ex.getMessage(); }
        Assert.areEqual('No match found', failure);
    }

    @IsTest
    static void casts() {
        Assert.isTrue((Object)5 instanceof Decimal);
        Assert.isTrue((Object)'001000000000001' instanceof Id);
        Object o = 5.5;
        String failure;
        try { Integer i = (Integer)o; } catch (TypeException e) { failure = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Decimal to Integer', failure);
        try { Long l = (Long)o; } catch (TypeException e) { failure = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Decimal to Long', failure);
        Object n = 5L;
        try { Integer i = (Integer)n; } catch (TypeException e) { failure = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Long to Integer', failure);
        Double d = 5.5;
        Object p = d;
        try { Integer i = (Integer)p; } catch (TypeException e) { failure = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Double to Integer', failure);
    }
}
