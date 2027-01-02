@IsTest
private class CoverageWide14MTest {
    static String error(Integer which) {
        try {
            switch on which {
                when 0 { 'abc'.charAt(5); }
                when 1 { 'abc'.codePointAt(5); }
                when 2 { 'abc'.codePointCount(0, 5); }
                when 3 { 'abc'.offsetByCodePoints(1, -2); }
                when 4 { Date.parse('2024-03-15'); }
                when 5 { Datetime.parse('3/15/2024 10:00 AM'); }
                when 6 { Date.valueOf('03/05/2024'); }
                when 7 { Date.parse(null); }
            }
        } catch (Exception e) {
            return e.getMessage();
        }
        return null;
    }

    @IsTest
    static void escaping() {
        Assert.areEqual('&eacute;&euro;&#39;', 'é€\''.escapeHtml4());
        Assert.areEqual('&eacute;€', 'é€'.escapeHtml3());
        Assert.areEqual('&lt;AA\'&eacute;', '&amp;lt;&#65;&#x41;&apos;&eacute;'.unescapeXml());
        Assert.areEqual('\\x3ca\\/\\x3e\\\'\\t\\u00E9', '<a/>\'\té'.escapeEcmaScript());
        Assert.areEqual(127, String.fromCharArray(new List<Integer>{127}).escapeJava().charAt(0));
        Assert.areEqual('A?', '\\101\\77'.unescapeJava());
    }

    @IsTest
    static void stripping() {
        Assert.areEqual('a b&c', '<p>a</p><p>b&amp;c</p>'.stripHtmlTags());
        Assert.areEqual('a bc', 'a<div>b</div>c'.stripHtmlTags());
        Assert.areEqual('a', '<script>x()</script>a<!-- c -->'.stripHtmlTags());
        Assert.areEqual('t', '<a href="x>y">t</a>'.stripHtmlTags());
        Assert.areEqual('a < b > c', '  a <  b > c '.stripHtmlTags());
        Assert.areEqual('&lt;', '&amp;lt;'.stripHtmlTags());
    }

    @IsTest
    static void dates() {
        Assert.areEqual(Date.newInstance(2050, 1, 1), Date.parse('1/1/50'));
        Assert.areEqual(Date.newInstance(1960, 1, 1), Date.parse(' 1/1/60'));
        Assert.areEqual(Date.newInstance(2024, 3, 5), Date.valueOf(' 2024-3-5 10:00:00'));
        Datetime moment = Datetime.newInstance(2024, 3, 5, 14, 7, 9);
        Assert.areEqual('3/5/2024, 2:07 PM', moment.format());
        Assert.isTrue(moment.formatLong().startsWith('3/5/2024, 2:07:09 PM '));
        Assert.areEqual(Datetime.newInstance(2024, 3, 5, 14, 7, 0), Datetime.parse(moment.format()));
        Assert.areEqual(0, Datetime.parse('3/5/2024, 12:00 am').hour());
    }

    @IsTest
    static void errors() {
        Assert.areEqual('Specified index is invalid.', error(0));
        Assert.areEqual('Starting position out of bounds: 5', error(1));
        Assert.areEqual('End position out of bounds: 5', error(2));
        Assert.areEqual('Code point offset out of bounds: -2', error(3));
        Assert.areEqual('Invalid date: 2024-03-15', error(4));
        Assert.areEqual('Invalid date/time: 3/15/2024 10:00 AM', error(5));
        Assert.areEqual('Invalid date: 03/05/2024', error(6));
        Assert.areEqual('Argument cannot be null.', error(7));
    }
}
