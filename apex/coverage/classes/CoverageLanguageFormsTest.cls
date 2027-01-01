@IsTest
private class CoverageLanguageFormsTest {
    enum InlineMood { HAPPY, SAD, CALM }

    class Holder {
        public String label;
        public Integer count;
        public Holder child;
        public List<String> items;
        public String greet() { return 'hi ' + label; }
    }

    static String pick(String value) {
        switch on value {
            when 'a' {
                return 'one';
            }
            when 'b', 'c' {
                return 'many';
            }
            when null {
                return 'none';
            }
            when else {
                return 'other';
            }
        }
    }

    static String describe(SObject s) {
        switch on s {
            when Account a {
                return 'account ' + a.Name;
            }
            when Contact c {
                return 'contact ' + c.LastName;
            }
            when null {
                return 'null';
            }
            when else {
                return 'other';
            }
        }
    }

    @IsTest
    static void safeNavigation() {
        Holder empty = null;
        Holder full = new Holder();
        full.label = 'x';
        full.count = 4;
        full.items = new List<String>{ 'i' };

        Assert.areEqual(null, empty?.label, 'null field');
        Assert.areEqual('x', full?.label, 'field');
        Assert.areEqual(null, empty?.greet(), 'null call');
        Assert.areEqual(null, full?.child?.label, 'chain');
        Assert.areEqual(null, empty?.items?.size(), 'null size');
        Integer size = full?.items?.size();
        Assert.areEqual(1, size, 'size');
        Integer count = full?.count;
        Assert.areEqual(4, count, 'int field');
        String text = null;
        Assert.areEqual(null, text?.toUpperCase(), 'null string');
        Assert.areEqual(null, [SELECT Id FROM Account WHERE Name = 'nobody']?.Id, 'empty query safe nav');
        empty?.items?.add('z');
        Account acct = null;
        Assert.areEqual(null, acct?.Name, 'sobject');
        Assert.areEqual(false, acct?.Name == 'x', 'comparison');
    }

    @IsTest
    static void nullCoalescing() {
        String missing = null;
        String present = 'here';
        Assert.areEqual('fallback', missing ?? 'fallback', 'fallback');
        Assert.areEqual('here', present ?? 'fallback', 'present');
        Assert.areEqual('c', missing ?? missing ?? 'c', 'chained');
        Account acct = null;
        Assert.areEqual('anon', acct?.Name ?? 'anon', 'with safe nav');
        Account real = new Account(Name = 'n');
        Assert.areEqual(7, real.NumberOfEmployees ?? 7, 'nullable int');
        List<String> none = null;
        List<String> list1 = none ?? new List<String>{ 'd' };
        Assert.areEqual(1, list1.size(), 'list');
        Integer len = none?.size() ?? 0;
        Assert.areEqual(0, len, 'safe size');
        Map<String, String> m = new Map<String, String>();
        Assert.areEqual('dflt', m.get('k') ?? 'dflt', 'map get');
    }

    @IsTest
    static void switchStatements() {
        Assert.areEqual('one', pick('a'), 'single');
        Assert.areEqual('many', pick('c'), 'multi');
        Assert.areEqual('none', pick(null), 'null');
        Assert.areEqual('other', pick('z'), 'else');
        Assert.areEqual('account A', describe(new Account(Name = 'A')), 'type');
        Assert.areEqual('contact C', describe(new Contact(LastName = 'C')), 'type 2');
        Assert.areEqual('null', describe(null), 'type null');
        Assert.areEqual('other', describe(new Lead()), 'type else');

        Integer result = 0;
        for (Integer i = 0; i < 4; i++) {
            switch on i {
                when 0 {
                    String shared = 'zero';
                    result += shared.length();
                }
                when 1, 2 {
                    String shared = 'ab';
                    result += shared.length();
                }
                when 3 {
                    continue;
                }
            }
            result += 10;
        }
        Assert.areEqual(38, result, 'int switch');

        String mood = '';
        switch on InlineMood.SAD {
            when HAPPY { mood = 'h'; }
            when SAD, CALM { mood = 's'; }
        }
        Assert.areEqual('s', mood, 'enum switch');

        String negative = '';
        Integer n = -1;
        switch on n {
            when -1 { negative = 'neg'; }
            when else { negative = 'pos'; }
        }
        Assert.areEqual('neg', negative, 'negative');
    }

    @IsTest
    static void enhancedForOverSets() {
        Set<String> values = new Set<String>{ 'a', 'b' };
        String joined = '';
        for (String v : values) {
            joined += v;
        }
        Assert.areEqual(2, joined.length(), 'set');
        Map<String, Integer> m = new Map<String, Integer>{ 'k' => 2, 'j' => 3 };
        Integer total = 0;
        for (String k : m.keySet()) {
            total += m.get(k);
        }
        for (Integer v : m.values()) {
            total += v;
        }
        for (String v : new Set<String>{ 'q' }) total++;
        Assert.areEqual(11, total, 'map views');
    }

    static String echo(String params, Integer fixed) {
        return params + fixed;
    }

    @IsTest
    static void csharpKeywordIdentifiers() {
        String fixed = 'f';
        String event = 'e';
        String params = 'p';
        String object = 'o';
        String string = 's';
        String joined = fixed + event + params + object + string;
        Assert.areEqual('fepos', joined, 'concat');
        Assert.areEqual('O', object.toUpperCase(), 'object call');
        Assert.areEqual(1, string.length(), 'string call');
        Assert.areEqual('s', string, 'string arg');
        Assert.areEqual('o', object, 'object arg');
        Assert.areEqual('x2', echo('x', 2), 'params');
        Object boxed = String.valueOf(5);
        Assert.areEqual('5', (String) boxed, 'types still work');

        Event ev = new Event(Subject = 'kw');
        for (Event e : new List<Event>{ ev }) {
            Assert.areEqual('kw', e.Subject, 'Event type');
        }
        for (String lock : new List<String>{ 'l' }) {
            Assert.areEqual('l', lock, 'loop var');
        }
        String checked = 'c';
        String out = 'o';
        String base = 'b';
        String internal = 'i';
        String readonly = 'r';
        String sealed = 's';
        String delegate = 'd';
        String ref = 'r';
        String operator = 'o';
        Assert.areEqual('cobirsdro', checked + out + base + internal + readonly + sealed + delegate + ref + operator, 'more keywords');
    }

    static Integer sizeOf(List<String> items) {
        return items?.size();
    }

    static String lower(String fixed) {
        switch on fixed.toLowerCase() {
            when 'a' {
                Integer k = 1;
                if (k == 1) {
                    return 'a';
                } else {
                    return 'never';
                }
            }
            when else {
                return 'z';
            }
        }
    }

    @IsTest
    static void relatedLanguageForms() {
        List<String> items = new List<String>();
        Assert.areEqual(0, sizeOf(items), 'safe return');
        Boolean entered = false;
        if (items?.isEmpty()) {
            entered = true;
        }
        Assert.isTrue(entered, 'safe condition');

        Integer unset = null;
        Integer chosen = unset ?? 5;
        Assert.areEqual(5, chosen, 'nullable local');

        Account acct = null;
        Account fallback = acct ?? new Account(Name = 'z');
        Assert.areEqual('z', fallback.Name, 'sobject fallback');
        Assert.areEqual('q!', (acct?.Name ?? 'q') + '!', 'parenthesized');
        Assert.isTrue((acct?.Name ?? 'q') == 'q', 'compared');
        Assert.areEqual('a', lower('A'), 'switch on call');

        String fixed = 'nobody';
        Assert.areEqual(0, [SELECT COUNT() FROM Account WHERE Name = :fixed], 'keyword bind');
    }
}
