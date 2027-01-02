@IsTest
private class CoverageWide7MTest {
    @IsTest static void tabIcons() {
        Schema.DescribeTabResult tab = Schema.describeTabs()[0].getTabs()[0];
        Assert.areEqual(5, tab.getIcons().size());
        Assert.areEqual('image/svg+xml', tab.getIcons()[2].getContentType());
        Assert.isTrue(tab.getIcons()[2].getUrl().endsWith('/standard/account.svg'));
        Assert.areEqual('5867E8', tab.getColors()[0].getColor());
    }

    @IsTest static void keywordsInLiterals() {
        String word = 'pri' + 'vate';
        Assert.areEqual(word, 'private');
        Assert.areEqual('"' + word + '"', '"private"');
        Assert.areEqual('static ' + 'public', 'static public');
        Assert.areEqual('Access' + 'Level.USER_MODE', 'AccessLevel.USER_MODE');
        Assert.areEqual('mxChainLit' + '() runs', 'mxChainLit() runs');
        Assert.areEqual(1, new Lit().mxChainLit());
    }

    class Lit {
        public Integer mxChainLit = 1;
        public Integer mxChainLit() { return this.mxChainLit; }
    }

    static String typeName(Object o) {
        try {
            Account a = (Account) o;
            return 'Account';
        } catch (Exception ex) {
            return ex.getMessage();
        }
    }
    static String itemType(Iterable<Object> o) { return typeName(o); }

    @IsTest static void iterableViews() {
        Assert.areEqual('Invalid conversion from runtime type Set<Id> to Account', itemType((Iterable<Object>) new Set<Id>()));
        Assert.areEqual('Invalid conversion from runtime type Set<Integer> to Account', itemType((Iterable<Object>) new Set<Integer>()));
        Set<Id> s = new Set<Id>{ '001000000000001' };
        Object o = (Iterable<Object>) s;
        Assert.isTrue(o instanceof Set<Id>);
        Assert.isTrue(o instanceof Iterable<Object>);
        Assert.isTrue(o === s);
        Assert.areEqual(1, ((Set<Id>) o).size());
        Iterable<Object> i = s;
        Assert.isTrue(i instanceof Set<Id>);
        Assert.areEqual('Invalid conversion from runtime type Set<Id> to Account', itemType(i));
        Iterable<Object> k = (Iterable<Object>) new Map<Id, String>().keySet();
        Assert.isFalse(k.iterator().hasNext());
        Iterable<Object> l = (Iterable<Object>) new List<String>{ 'a' };
        Assert.areEqual('a', l.iterator().next());
    }

    class Config { Integer maxRecords; }
    static Integer parsed(Object x) { return Integer.valueOf(x); }

    @IsTest static void nullValueOf() {
        Object x;
        Integer i;
        Decimal d;
        Config c = new Config();
        Assert.areEqual(' LIMIT 10', ' LIMIT ' + (Integer.valueOf(c.maxRecords) ?? 10));
        Assert.areEqual(10, Integer.valueOf(x) ?? 10);
        Assert.areEqual(10, Integer.valueOf(i) ?? 10);
        Assert.areEqual(10, Integer.valueOf(d) ?? 10);
        Assert.isTrue((Double.valueOf(x) ?? 10) == 10);
        Assert.isTrue(Integer.valueOf(x) == null);
        Assert.isFalse(Integer.valueOf(x) != null);
        Assert.isNull(String.valueOf(Integer.valueOf(x)));
        Assert.isNull(parsed(x));
        List<Integer> l = new List<Integer>{ Integer.valueOf(x) };
        l.add(Integer.valueOf(x));
        Assert.isNull(l[0]);
        Assert.isNull(l[1]);
        x = 7;
        Assert.areEqual(7, Integer.valueOf(x) ?? 10);
        Assert.areEqual('7', String.valueOf(Integer.valueOf(x)));
        Assert.areEqual(7, parsed(x));
        Assert.isTrue((Double.valueOf(x) ?? 10) == 7);
        String s;
        try {
            Integer.valueOf(s);
            Assert.fail('expected an error');
        } catch (NullPointerException e) {
            Assert.isNotNull(e);
        }
    }
}
