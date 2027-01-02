@IsTest
private class CoverageWide15MTest {
    static String error(Integer which) {
        try {
            Matcher m = Pattern.compile('a').matcher('a');
            m.find();
            switch on which {
                when 0 { Pattern.compile('a{x}'); }
                when 1 { Pattern.compile('\\y'); }
                when 2 { m.group(3); }
                when 3 { m.start(3); }
                when 4 { m.find(5); }
                when 5 { m.region(0, 5); }
                when 6 { m.replaceAll('$5'); }
                when 7 { Pattern.compile(null); }
                when 8 { new SelectOption(null, 'l'); }
                when 9 { 'abc'.replaceAll('(', 'x'); }
            }
        } catch (Exception e) {
            return e.getMessage();
        }
        return null;
    }

    @IsTest
    static void regexClasses() {
        Assert.isFalse(Pattern.matches('\\w', 'é'));
        Assert.isTrue(Pattern.matches('(?U)\\w', 'é'));
        Assert.isFalse(Pattern.matches('\\s', '\u00a0'));
        Assert.isTrue(Pattern.matches('\\h\\v\\R', ' \n\r\n'));
        Assert.isFalse(Pattern.matches('.', '\r'));
        Assert.isTrue(Pattern.matches('(?s).', '\r'));
        Assert.areEqual('aéb', 'aéb'.replaceAll('\\w\\w', 'x'));
        Assert.areEqual('xéx', 'aéb'.replaceAll('\\w', 'x'));
        Assert.isTrue(Pattern.matches('\\p{IsLatin}+\\p{InGreek}\\pL', 'abαc'));
        Assert.isTrue(Pattern.matches('\\0101', 'A'));
    }

    @IsTest
    static void regexSyntax() {
        Assert.areEqual('-b-', 'abc'.replaceAll('[a-z&&[^b]]', '-'));
        Assert.isTrue(Pattern.matches('[a-d[m-p]]', 'n'));
        Assert.isFalse(Pattern.matches('[^a[b]]', 'b'));
        Assert.areEqual('x', 'aab'.replaceAll('a++b', 'x'));
        Assert.isFalse(Pattern.matches('(?i)é', 'É'));
        Assert.isTrue(Pattern.matches('(?i)a[b-d](?-i)e', 'ACe'));
        Assert.isFalse(Pattern.matches('(?i)a(?-i)e', 'AE'));
        Assert.isTrue(Pattern.matches('(?iu)é', 'É'));
        Assert.areEqual('a-b', 'ab'.replaceAll('(?<n>a)(b)', '$1-$2'));
        Matcher m = Pattern.compile('(?<n>a)(b)').matcher('ab');
        m.find();
        Assert.areEqual('ab', m.group(1) + m.group(2));
        Assert.areEqual('ba', m.replaceAll('$2${n}'));
        Assert.isTrue(Pattern.matches('(?<n>a)(b)\\2', 'abb'));
    }

    @IsTest
    static void errors() {
        Assert.isTrue(error(0).startsWith('Invalid regex: Illegal repetition near index 2'));
        Assert.isTrue(error(1).startsWith('Invalid regex: Illegal/unsupported escape sequence near index 1'));
        Assert.areEqual('Group index out of bounds (parameter 1): No group 3', error(2));
        Assert.areEqual('Group index out of bounds (parameter 1): No group 3', error(3));
        Assert.areEqual('Starting index out of bounds (parameter 1): Illegal start index', error(4));
        Assert.areEqual('Start/end index out of bounds: end', error(5));
        Assert.areEqual('No group 5', error(6));
        Assert.areEqual('Null regex', error(7));
        Assert.areEqual('Argument 1 cannot be null', error(8));
        Assert.isTrue(error(9).startsWith('Invalid regex: Unclosed group'));
    }

    @IsTest
    static void smallApis() {
        SelectOption o = new SelectOption('v', 'l', true);
        Assert.isTrue(o.getEscapeItem());
        o.setEscapeItem(false);
        o.setValue('w');
        Assert.isFalse(o.getEscapeItem());
        Assert.areEqual('System.SelectOption[value="w", label="l", disabled="true"]', String.valueOf(o));
        Assert.areEqual(927804725, System.hashCode(Id.valueOf('001A0000006Vm9rIAC')));
        Messaging.SingleEmailMessage e = new Messaging.SingleEmailMessage();
        e.setToAddresses(new List<String>{'bad'});
        e.setPlainTextBody('b');
        Messaging.SendEmailResult[] r = Messaging.sendEmail(new List<Messaging.Email>{e}, false);
        Assert.areEqual('(toAddresses, bad)', String.valueOf(r[0].getErrors()[0].getFields()));
    }
}
