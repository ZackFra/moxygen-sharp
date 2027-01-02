@IsTest
private class CoverageWide21CTest {
    static String fmt(String pattern, List<Object> args) {
        try { return String.format(pattern, args); }
        catch (Exception e) { return e.getTypeName() + ': ' + e.getMessage(); }
    }

    @IsTest
    static void stringCase() {
        Assert.isFalse('a1'.isAllLowerCase());
        Assert.isFalse('A B'.isAllUpperCase());
        Assert.isTrue('ab'.isAllLowerCase());
        Assert.areEqual(2, 'abc'.compareTo('a'));
        Assert.areEqual(-3, 'a'.compareTo('abcd'));
        Assert.areEqual('i', '\u0130'.toLowerCase());
        Assert.areEqual(962, 'A\u03a3'.toLowerCase().charAt(1));
        Assert.areEqual(963, '\u03a3'.toLowerCase().charAt(0));
        Assert.areEqual(453, '\u01c6x'.capitalize().charAt(0));
        Assert.areEqual(454, '\u01c5'.swapCase().charAt(0));
        Assert.areEqual(3, 'a \u00a0b'.deleteWhitespace().length());
        Assert.isFalse('\u00a0'.isWhitespace());
        Assert.isFalse('\u00a0'.containsWhitespace());
        Assert.areEqual('a  b', ' \u00a0a\u00a0\u00a0b '.normalizeSpace());
        Assert.areEqual(65535, String.fromCharArray(new List<Integer>{ -1 }).charAt(0));
    }

    @IsTest
    static void nullArguments() {
        Integer caught = 0;
        try { 'abc'.containsIgnoreCase(null); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { 'abc'.substringBefore(null); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { 'abc'.rightPad(5, null); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { 'abc'.overlay(null, 0, 1); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { Date.today().daysBetween(null); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { Datetime.newInstanceGmt(Date.today(), null); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { Datetime.now().format('HH:mm', null); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        Integer missing;
        Decimal amount = 1.5;
        try { amount.setScale(missing); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        try { Date.isLeapYear(missing); } catch (NullPointerException e) { Assert.areEqual('Argument cannot be null.', e.getMessage()); caught++; }
        Assert.areEqual(9, caught);
        Object nothing;
        Assert.isNull(Date.valueOf(nothing));
    }

    @IsTest
    static void messageFormat() {
        List<Object> args = new List<Object>{ 1.50, 'x' };
        Assert.areEqual('1.50', fmt('{0}', args));
        Assert.areEqual('System.StringException: Bad argument syntax: [at pattern index 1] "}"', fmt('{}', args));
        Assert.areEqual('System.StringException: Cannot format given Object as a Number', fmt('{0,number}', args));
        Assert.areEqual('System.StringException: Cannot format given Object (java.lang.String) as a Date', fmt('{0,date}', args));
        Assert.areEqual('System.StringException: Unknown format type "foo"', fmt('{0,foo}', args));
        Assert.areEqual('System.StringException: \'1.50\' is not a Number', fmt('{0,choice,0#a}', args));
        Assert.areEqual('{5}', fmt('{5,number}', args));
        Assert.areEqual('hit', fmt('{1,select,x{hit} other{miss}}', args));
        Assert.areEqual('System.NullPointerException: Argument cannot be null.', fmt(null, args));
    }

    @IsTest
    static void dates() {
        Datetime t = Datetime.newInstanceGmt(2021, 3, 7, 15, 4, 5);
        try { t.formatGmt('yyyy \'x'); Assert.fail('quote'); }
        catch (StringException e) { Assert.areEqual('Unrecognized format: yyyy \'x', e.getMessage()); }
        Assert.areEqual('Eastern Standard Time', t.format('zzzz', 'EST'));
        Assert.areEqual('EST', t.format('z', 'EST5EDT'));
        Assert.areEqual('1/1/0099', Date.newInstance(99, 1, 1).format());
        Time m = Time.newInstance(13, 4, 5, 67);
        Assert.areEqual('20:04:05.067Z', String.valueOf(m.addHours(2147483647)));
        Assert.areEqual('09:35:28.714Z', String.valueOf(m.addMilliseconds(2147483647)));
    }

    @IsTest
    static void numbers() {
        Double zero = -0.0;
        Assert.areEqual('0.0', String.valueOf(zero));
        Double nan = Double.valueOf('NaN');
        Assert.isTrue(nan == nan);
        Assert.isFalse(nan == 1);
        Double ratio = 0.1;
        Assert.areEqual('0.3', String.valueOf(ratio + 0.2));
        ratio += 0.2;
        Assert.areEqual('0.3', String.valueOf(ratio));
        Double base = 1.5;
        Assert.areEqual('1.650', String.valueOf(base * 1.10));
        Assert.areEqual('2.60a', base + 1.10 + 'a');
        try { JSON.deserializeUntyped('[99999999999999999999]'); Assert.fail('range'); }
        catch (JSONException e) { Assert.areEqual('For input string: "99999999999999999999" at [line:1, column:2]', e.getMessage()); }
    }

    @IsTest
    static void collections() {
        Assert.areEqual(248, new List<Decimal>{ 7 }.hashCode());
        Assert.areEqual(1262, new List<Boolean>{ true }.hashCode());
        Assert.areEqual(4, new Set<Integer>{ 1, 2 }.hashCode());
        Assert.areEqual(97, new Map<String, Integer>{ 'a' => 1 }.hashCode());
        Assert.areEqual(86400031, new List<Date>{ Date.newInstance(1970, 1, 2) }.hashCode());
        Assert.isTrue(new Map<String, Object>{ 'a' => 1 }.equals(new Map<String, Integer>{ 'a' => 1 }));
        List<Object> mixed = new List<Object>{ 3, 1L, 2 };
        mixed.sort();
        Assert.areEqual('(2, 3, 1)', String.valueOf(mixed));
        List<Double> doubles = new List<Double>{ 3.5, Double.valueOf('NaN'), 1 };
        doubles.sort();
        Assert.areEqual('(1.0, 3.5, NaN)', String.valueOf(doubles));
        List<Integer> items = new List<Integer>{ 1, 2, 3 };
        Iterator<Integer> it = items.iterator();
        it.next();
        items.set(1, 9);
        Assert.areEqual(9, it.next());
    }
}
