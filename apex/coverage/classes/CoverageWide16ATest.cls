@IsTest
private class CoverageWide16ATest {
    enum Color { RED, GREEN }
    class Boom implements Comparator<Integer> {
        public Integer compare(Integer a, Integer b) { throw new DmlException('m'); }
    }
    class Key {
        public Boolean equals(Object o) { throw new DmlException('m'); }
        public Integer hashCode() { return 1; }
    }
    class NullKey {
        public Boolean equals(Object o) { return true; }
        public Integer hashCode() { return null; }
    }
    class Shown { public override String toString() { throw new DmlException('m'); } }
    class Block { { throw new DmlException('m'); } }
    public class Built { public Built() { throw new DmlException('m'); } }
    class MyException extends Exception { public override String getMessage() { return 'o'; } }

    static String frames(Exception e) {
        List<String> out = new List<String>();
        for (String line : e.getStackTraceString().split('\n')) {
            out.add(line.substringBefore(':').removeStart('Class.CoverageWide16ATest.'));
            if (out.size() == 3) break;
        }
        return String.join(out, ' > ');
    }

    @IsTest
    static void breakLeavesLoop() {
        Integer r = 0;
        for (Integer x = 0; x < 4; x++) {
            switch on x {
                when 1 { continue; }
                when 3 { break; }
                when else { r += 10; }
            }
            r++;
        }
        Assert.areEqual(22, r);
        r = 0;
        for (Integer x = 0; x < 3; x++) {
            switch on x {
                when 1 { for (Integer y = 0; y < 3; y++) { break; } r += 10; }
            }
            r++;
        }
        Assert.areEqual(13, r);
        r = 0;
        while (r < 5) { r++; switch on r { when 2 { String s = 'a'; if (s == 'a') break; } } }
        Assert.areEqual(2, r);
    }

    @IsTest
    static void valueOfExpressions() {
        Integer a = 3; Integer b = 2; Decimal d = 3.0; Boolean f = true; Integer n = null;
        Assert.areEqual('true', String.valueOf(d == a));
        Assert.areEqual('true', String.valueOf(a > b));
        Assert.areEqual('false', String.valueOf(!f));
        Assert.areEqual('true', String.valueOf(f && a != b));
        Assert.areEqual('12', String.valueOf(a << b));
        Assert.areEqual('3', String.valueOf(n ?? a));
        Account acc = new Account();
        Assert.areEqual('d', acc.Owner?.Name ?? 'd');
    }

    @IsTest
    static void arithmetic() {
        Integer i = -2147483647 - 1;
        Assert.areEqual(i, i / -1);
        Assert.areEqual(0, Math.mod(i, -1));
        Long l = -9223372036854775807L - 1;
        Long m = l; m /= -1;
        Assert.areEqual(l, m);
        Account a = new Account(NumberOfEmployees = 7);
        a.NumberOfEmployees /= 2; a.NumberOfEmployees++; --a.NumberOfEmployees;
        Assert.areEqual(3, a.NumberOfEmployees);
        Account empty = new Account();
        Integer caught = 0;
        try { empty.NumberOfEmployees += 2; } catch (NullPointerException e) { caught++; }
        try { empty.AnnualRevenue++; } catch (NullPointerException e) { caught++; }
        Assert.areEqual(2, caught);
    }

    @IsTest
    static void safeNavigationCondition() {
        String s = null;
        Integer caught = 0;
        try { if (s?.contains('a')) caught += 10; } catch (NullPointerException e) { caught++; }
        try { if (!s?.contains('a')) caught += 10; } catch (NullPointerException e) { caught++; }
        Assert.areEqual(2, caught);
        Boolean z = s?.contains('a');
        Assert.isNull(z);
    }

    @IsTest
    static void casts() {
        Object text = '12';
        Object flag = true;
        Object real = Double.valueOf(2.5);
        List<String> errors = new List<String>();
        try { Integer v = (Integer) text; } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Decimal v = (Decimal) flag; } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Long v = (Long) real; } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Color v = (Color) text; } catch (TypeException e) { errors.add(e.getMessage()); }
        try { Type v = (Type) text; } catch (TypeException e) { errors.add(e.getMessage()); }
        String p = 'Invalid conversion from runtime type ';
        Assert.areEqual(new List<String>{ p + 'String to Integer', p + 'Boolean to Decimal', p + 'Double to Long',
            p + 'String to CoverageWide16ATest.Color', p + 'String to System.Type' }, errors);
    }

    @IsTest
    static void collections() {
        Assert.areEqual(1, new Set<Account>{ new Account(Name = 'a'), new Account(Name = 'a') }.size());
        Assert.areEqual(1, new Map<Account, Integer>{ new Account(Name = 'a') => 1 }.get(new Account(Name = 'a')));
        List<Integer> l = new List<Integer>{ 1, 2 };
        for (Integer i : l) { l.addAll(new List<Integer>()); l.set(0, 5); }
        Assert.areEqual(5, l[0]);
        try {
            new List<List<Integer>>{ new List<Integer>{ 2 }, new List<Integer>{ 1 } }.sort();
            Assert.fail('expected');
        } catch (ListException e) { Assert.areEqual('One or more of the items in this list is not Comparable.', e.getMessage()); }
        try { new Set<NullKey>{ new NullKey() }; Assert.fail('expected'); } catch (NullPointerException e) { }
    }

    @IsTest
    static void traces() {
        try { new List<Integer>{ 1, 2 }.sort(new Boom()); } catch (Exception e) { Assert.areEqual('Boom.compare > External entry point > traces', frames(e)); }
        try { new List<Key>{ new Key() }.contains(new Key()); } catch (Exception e) { Assert.areEqual('Key.equals > External entry point > traces', frames(e)); }
        try { String.valueOf(new Shown()); } catch (Exception e) { Assert.isTrue(frames(e).startsWith('Shown.toString > traces')); }
        try { new Block(); } catch (Exception e) { Assert.isTrue(frames(e).startsWith('Block.<init> > traces')); }
        try { Type.forName('CoverageWide16ATest.Built').newInstance(); } catch (Exception e) { Assert.isTrue(frames(e).startsWith('traces')); }
        Assert.areEqual('MyException:[]: m', new MyException('m').toString());
    }
}
