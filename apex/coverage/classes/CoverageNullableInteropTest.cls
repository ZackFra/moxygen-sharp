@IsTest
private class CoverageNullableInteropTest {
    static final Integer K = 3;
    static Integer counter = 0;
    class Holder {
        public Integer v { get; set; }
        public Decimal d = 1;
        public Boolean flagOn = true;
    }
    class Cmp implements Comparator<Integer> {
        public Integer compare(Integer a, Integer b) { return b - a; }
    }
    static void over(Integer a) {}
    static void over(Decimal a) {}
    static void over(String a) {}
    @IsTest
    static void mixedNumericUsage() {
        Integer a = 2, b = 3;
        Integer[] arr = new Integer[3];
        arr[0] = 1;
        Integer[] arr2 = new Integer[]{1, 2};
        Decimal d = 2.345;
        Long l = 10L;
        Double f = 2.5;
        Boolean t = true;
        Account acct = new Account(Name='x', NumberOfEmployees=a, AnnualRevenue=d);
        acct.AnnualRevenue += d;
        acct.NumberOfEmployees += 1;
        acct.NumberOfEmployees++;
        if (acct.AnnualRevenue > d || acct.NumberOfEmployees >= a) { counter++; }
        Decimal s = acct.AnnualRevenue + d;
        Decimal s2 = d * acct.AnnualRevenue;
        Decimal m1 = Math.max(acct.AnnualRevenue, d);
        Decimal m2 = Math.max(d, acct.AnnualRevenue);
        Decimal m3 = Math.max(d, 0);
        Integer m4 = Math.max(a, b);
        Double m5 = Math.floor(d);
        Integer m6 = Math.round(d);
        Integer m7 = Math.abs(a);
        Decimal m8 = Math.min(a, d);
        Long m9 = Math.max(l, a);
        Decimal r = d.setScale(a).divide(d, 2).abs();
        Decimal r2 = acct.AnnualRevenue.setScale(a);
        String str = 'hello world'.leftPad(a).substring(a, b) + d + l + f + t;
        str += a;
        str += t;
        Integer c1 = (Integer)d;
        Integer c2 = (Integer)(d * 2);
        Integer c3 = (Integer)Math.floor(f);
        Integer c4 = Integer.valueOf(d);
        Decimal c5 = Decimal.valueOf(a);
        Double c6 = (Double)d;
        Long c7 = (Long)a;
        Integer c8 = t ? a : null;
        Decimal c9 = t ? a : d;
        Integer c10 = t ? a : acct.NumberOfEmployees;
        Integer c11 = c8 ?? acct.NumberOfEmployees;
        Integer c12 = acct.NumberOfEmployees ?? a;
        Decimal c13 = a ?? d;
        Decimal c14 = a ?? 1.5;
        c8 ??= 4;
        Integer bits = (a & b) | (a ^ b) | (a << 1) | ~a;
        Integer neg = -a + +b;
        --a; ++b; a--;
        while (t) { t = false; }
        do { a++; } while (a < 5 && t);
        if (t || a > 1) {}
        Boolean both = t && a > 1;
        Boolean mix = t == true;
        over(a); over(d); over(1); over(1.5);
        List<Integer> li = new List<Integer>{1,2,3};
        li.sort(new Cmp());
        li.add(a, b);
        li[0] += a;
        li[1]++;
        Map<Integer, Integer> mm = new Map<Integer, Integer>();
        mm.put(a, b);
        Integer got = mm.get(a) + 1;
        for (Integer k : mm.keySet()) { got += mm.get(k); }
        Holder h = new Holder();
        h.v = a;
        h.d += d;
        if (h.flagOn) { h.v++; }
        Integer hv = h?.v ?? 0;
        Datetime dt = Datetime.newInstance(2020, 1, a, b, 0, 0);
        Long ms = dt.getTime();
        Integer diff = Date.today().daysBetween(Date.today().addDays(a));
        Time tm = Time.newInstance(a, b, 0, 0);
        JSONGenerator g = JSON.createGenerator(false);
        g.writeStartObject();
        g.writeNumberField('a', a);
        g.writeNumberField('d', d);
        g.writeBooleanField('t', t);
        g.writeFieldName('l');
        g.writeNumber(l);
        g.writeEndObject();
        HttpRequest req = new HttpRequest();
        req.setTimeout(a);
        switch on a { when 1, 2 { a = 1; } when else { a = 1; } }
        switch on K { when 3 { } }
        Object o = d;
        switch on o { when Decimal dd { } when else {} }
        System.assertEquals(1, a == 1 ? 1 : 0);
        System.assert(a == 1);
        Integer idx = 'abc'.indexOf('b');
        String sub = 'abcdef'.mid(idx, a);
        List<Decimal> ld = new List<Decimal>{ a, d, 1 };
        Map<String, List<Integer>> nested = new Map<String, List<Integer>>();
        nested.put('k', li);
        Integer nn = nested.get('k')?.get(0);
        Boolean eq = a.equals(b);
        Integer hc = a.hashCode();
        String ts = a.toString() + t.toString() + d.toPlainString();
        Integer lim = [SELECT COUNT() FROM Account LIMIT :a];
        Decimal pct = (Decimal)a / b * 100;
        Integer mod = a % b;
        mod %= 2; mod /= 1;
        d /= 2;
        f += a;
        l += a;
        Boolean cmp2 = a < l && l <= d && f > a;
        Integer fromObj = (Integer)JSON.deserializeUntyped('3');
        Boolean fb = (Boolean)JSON.deserializeUntyped('true');
        Integer chained = a = b;
        Integer tern = a > b ? a : b > 0 ? b : 0;
        Assert.areEqual(4, li[0]);
        Assert.areEqual(1, counter);
        Assert.areEqual(2, c8);
        Assert.areEqual(3, fromObj);
        Assert.isTrue(fb);
    }
}
