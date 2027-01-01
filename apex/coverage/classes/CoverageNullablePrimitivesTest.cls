@IsTest
private class CoverageNullablePrimitivesTest {
    class Wrapper {
        public Integer count;
        public Long big;
        public Decimal amount;
        public Double ratio;
        public Boolean flag;
        public Integer prop { get; set; }
        public List<Integer> items;
        public Map<String, Decimal> prices;
    }

    class Ranked implements Comparable {
        public Integer rank;
        public Ranked(Integer rank) { this.rank = rank; }
        public Integer compareTo(Object other) {
            Ranked that = (Ranked)other;
            return rank - that.rank;
        }
    }

    static Integer staticCounter;

    static Integer findNothing() { return null; }
    static Long findLong() { return null; }
    static Decimal findDecimal(Boolean present) { return present ? 2.5 : null; }
    static Boolean findFlag() { return null; }
    static Integer orZero(Integer value) { return value ?? 0; }
    static Boolean isMissing(Decimal value) { return value == null; }
    static Object boxed(Integer value) { return value; }

    static String describe(Integer value) {
        switch on value {
            when null { return 'none'; }
            when 1 { return 'one'; }
            when else { return 'other'; }
        }
    }

    @IsTest
    static void localsDefaultToNull() {
        Integer n;
        Long l;
        Decimal d;
        Double f;
        Boolean b;
        Assert.isTrue(n == null, 'integer');
        Assert.isTrue(l == null, 'long');
        Assert.isTrue(d == null, 'decimal');
        Assert.isTrue(f == null, 'double');
        Assert.isTrue(b == null, 'boolean');
        Assert.isFalse(n != null, 'not null');
        Assert.areEqual(null, n);
        Assert.isNull(n);
        Assert.isNull(staticCounter);
        n = 4;
        Assert.isTrue(n != null);
        Assert.areEqual(4, n);
        Assert.isNotNull(n);
        n = null;
        Assert.areEqual(null, n);
        Integer explicitNull = null;
        Assert.areEqual(9, explicitNull ?? 9);
    }

    @IsTest
    static void mapLookups() {
        Map<String, Integer> counts = new Map<String, Integer>{ 'a' => 2 };
        Assert.areEqual(5, counts.get('missing') ?? 5);
        Assert.areEqual(2, counts.get('a') ?? 5);
        Assert.isTrue(counts.get('missing') == null);
        Assert.isTrue(counts.get('a') != null);
        Integer missing = counts.get('missing');
        Assert.areEqual(null, missing);
        counts.put('a', (counts.get('a') ?? 0) + 1);
        counts.put('b', (counts.get('b') ?? 0) + 1);
        Assert.areEqual(3, counts.get('a'));
        Assert.areEqual(1, counts.get('b'));
        Assert.isNull(counts.put('c', 7));
        Map<String, Boolean> flags = new Map<String, Boolean>();
        Assert.isTrue(flags.get('x') == null);
        Assert.areEqual(false, flags.get('x') ?? false);
        Map<Integer, Decimal> byId = new Map<Integer, Decimal>{ 1 => 1.5 };
        Integer key = 1;
        Assert.areEqual(1.5, byId.get(key));
    }

    @IsTest
    static void safeNavigation() {
        List<String> none = null;
        List<String> some = new List<String>{ 'a', 'b' };
        Assert.areEqual(0, none?.size() ?? 0);
        Assert.areEqual(2, some?.size() ?? 0);
        Assert.areEqual(0, orZero(none?.size()));
        Assert.areEqual(2, orZero(some?.size()));
        Integer size = none?.size();
        Assert.isNull(size);
        Wrapper w = null;
        Assert.isNull(w?.count);
        Assert.areEqual(3, w?.count ?? 3);
    }

    @IsTest
    static void methodsFieldsAndParameters() {
        Assert.isNull(findNothing());
        Assert.isNull(findLong());
        Assert.isNull(findDecimal(false));
        Assert.areEqual(2.5, findDecimal(true));
        Assert.isNull(findFlag());
        Assert.areEqual(0, orZero(null));
        Assert.areEqual(8, orZero(8));
        Assert.isTrue(isMissing(null));
        Assert.isFalse(isMissing(1));
        Wrapper w = new Wrapper();
        Assert.isNull(w.count);
        Assert.isNull(w.big);
        Assert.isNull(w.amount);
        Assert.isNull(w.ratio);
        Assert.isNull(w.flag);
        Assert.isNull(w.prop);
        w.prop = 3;
        Assert.areEqual(3, w.prop);
        Assert.areEqual('none', describe(null));
        Assert.areEqual('one', describe(1));
        Assert.areEqual('other', describe(5));
    }

    @IsTest
    static void sobjectFields() {
        Account acct = new Account(Name = 'Nullable');
        Assert.isTrue(acct.NumberOfEmployees == null);
        Integer employees = acct.NumberOfEmployees;
        Assert.isNull(employees);
        Decimal revenue = acct.AnnualRevenue;
        Assert.isNull(revenue);
        acct.NumberOfEmployees = employees;
        Assert.isNull(acct.NumberOfEmployees);
        employees = 12;
        acct.NumberOfEmployees = employees;
        revenue = 100.5;
        acct.AnnualRevenue = revenue;
        insert acct;
        Account loaded = [SELECT NumberOfEmployees, AnnualRevenue FROM Account WHERE NumberOfEmployees = :employees];
        Assert.areEqual(12, loaded.NumberOfEmployees);
        Assert.areEqual(100.5, loaded.AnnualRevenue);
        Set<Integer> sizes = new Set<Integer>{ 12 };
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE NumberOfEmployees IN :sizes]);
        Integer cast = (Integer)loaded.get('NumberOfEmployees');
        Assert.areEqual(12, cast);
        loaded.put('NumberOfEmployees', cast + 0);
        loaded.put('AnnualRevenue', revenue);
        Assert.areEqual(100.5, loaded.get('AnnualRevenue'));
    }

    @IsTest
    static void jsonRoundTrip() {
        Wrapper w = new Wrapper();
        w.amount = 3.25;
        w.items = new List<Integer>{ 1, null, 3 };
        w.prices = new Map<String, Decimal>{ 'x' => 2, 'y' => null };
        String payload = JSON.serialize(w);
        Map<String, Object> raw = (Map<String, Object>)JSON.deserializeUntyped(payload);
        Assert.isTrue(raw.containsKey('count'));
        Assert.isNull(raw.get('count'));
        Assert.isNull(raw.get('flag'));
        Assert.areEqual(3.25, raw.get('amount'));
        Assert.isFalse(JSON.serialize(w, true).contains('"count"'));
        Wrapper back = (Wrapper)JSON.deserialize(payload, Wrapper.class);
        Assert.isNull(back.count);
        Assert.isNull(back.big);
        Assert.isNull(back.ratio);
        Assert.isNull(back.flag);
        Assert.areEqual(3.25, back.amount);
        Assert.isNull(back.items[1]);
        Assert.areEqual(3, back.items[2]);
        Assert.areEqual(2, back.prices.get('x'));
        Assert.isNull(back.prices.get('y'));
        Integer single = (Integer)JSON.deserialize('5', Integer.class);
        Assert.areEqual(5, single);
        Assert.areEqual('5', JSON.serialize(single));
        List<Integer> list1 = (List<Integer>)JSON.deserialize('[4,5]', List<Integer>.class);
        Assert.areEqual(5, list1[1]);
    }

    @IsTest
    static void arithmeticOnNullThrows() {
        Integer n;
        Decimal d;
        Integer caught = 0;
        try { Integer r = n + 1; } catch (NullPointerException e) { caught++; }
        try { Integer r = 1 - n; } catch (NullPointerException e) { caught++; }
        try { Integer r = n * n; } catch (NullPointerException e) { caught++; }
        try { Decimal r = d / 2; } catch (NullPointerException e) { caught++; }
        try { n++; } catch (NullPointerException e) { caught++; }
        try { n += 1; } catch (NullPointerException e) { caught++; }
        try { Integer r = -n; } catch (NullPointerException e) { caught++; }
        Assert.areEqual(7, caught);
        Assert.isFalse(n > 0);
        Assert.isFalse(n < 0);
    }

    @IsTest
    static void objectInterop() {
        Integer n = 5;
        Object o = n;
        Assert.isTrue(o instanceof Integer);
        Assert.areEqual(5, (Integer)o);
        Object none = null;
        Integer fromNull = (Integer)none;
        Assert.isNull(fromNull);
        Assert.isTrue(boxed(n) instanceof Integer);
        List<Object> objs = new List<Object>{ n };
        objs.add(n);
        Assert.isTrue(objs[0] instanceof Integer);
        Assert.isTrue(objs[1] instanceof Integer);
        Map<String, Object> m = new Map<String, Object>{ 'k' => n };
        m.put('j', n);
        Assert.areEqual(5, (Integer)m.get('k'));
        Assert.isTrue(m.get('j') instanceof Integer);
        Decimal widened = (Decimal)o;
        Assert.areEqual(5, widened);
    }

    @IsTest
    static void ordinaryUsage() {
        Integer total = 0;
        for (Integer i = 0; i < 5; i++) {
            total += i;
        }
        Assert.areEqual(10, total);
        total -= 2;
        total *= 3;
        Assert.areEqual(24, total);
        Long big = total;
        Decimal dec = total;
        Double dbl = 1.5;
        dbl = dbl * 2;
        Assert.areEqual(24, big);
        Assert.areEqual(25.5, dec + 1.5);
        Assert.areEqual(3, dbl.intValue());
        Assert.areEqual(24, Math.max(total, 3));
        Assert.areEqual(24, Math.min(dec, dec));
        Assert.areEqual(2, Math.mod(total, 11));
        Assert.areEqual('24', String.valueOf(total));
        Assert.areEqual('24', total.format());
        Assert.areEqual('n=24', 'n=' + total);
        Boolean yes = total > 3;
        Boolean no = false;
        if (yes && !no) { total++; }
        if (no || yes) { total++; }
        Assert.areEqual(26, total);
        Assert.areEqual('y', yes ? 'y' : 'n');
        Integer pick = yes ? total : 0;
        Assert.areEqual(26, pick);
        Integer pick2 = no ? 0 : total;
        Assert.areEqual(26, pick2);
        List<Integer> nums = new List<Integer>{ 3, 1, 2 };
        nums.sort();
        Assert.areEqual(1, nums[0]);
        Assert.areEqual('b', 'abc'.substring(nums[0], nums[1]));
        Set<Integer> seen = new Set<Integer>(nums);
        Assert.isTrue(seen.contains(2));
        Integer sum = 0;
        for (Integer v : nums) { sum += v; }
        Assert.areEqual(6, sum);
        Date day = Date.newInstance(2024, 1, 10);
        Integer offset = 2;
        Assert.areEqual(12, (day + offset).day());
        Assert.areEqual(12, day.addDays(offset).day());
        Comparable ranked = new Ranked(2);
        Assert.areEqual(1, ranked.compareTo(new Ranked(1)));
        List<Integer> chars = 'A'.getChars();
        Assert.areEqual(65, chars[0]);
    }
}
