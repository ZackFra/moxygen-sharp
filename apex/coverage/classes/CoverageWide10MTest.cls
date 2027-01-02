@IsTest
private class CoverageWide10MTest {
    enum Color { RED, GREEN }
    class MyException extends Exception {}
    static String shared;

    static String error(Integer which) {
        try {
            switch on which {
                when 0 { Double z = 0; Double ratio = 1; ratio /= z; }
                when 1 { Double z = 0; Double ratio = 1 / z; }
                when 2 { new List<Integer>{1}.add(1, 2); }
                when 3 { JSON.deserializeUntyped('{bad}'); }
                when 4 { JSON.deserializeUntyped('[1 2]'); }
                when 5 { JSON.deserialize('"WARN"', LoggingLevel.class); }
                when 6 { Pattern.compile('('); }
                when 7 { JSON.deserialize('["BLUE"]', List<Color>.class); }
            }
        } catch (Exception e) {
            return e.getMessage();
        }
        return null;
    }

    @IsTest
    static void textRules() {
        String s = null;
        s += 'a';
        s += 5;
        Assert.areEqual('nulla5', s);
        shared += 'x';
        Assert.areEqual('nullx', shared);
        Assert.areEqual('2.5 null', (false ? 1 : 2.5) + ' ' + (true ? null : 'a'));
        Assert.areEqual('a\\\\b\\\'c', String.escapeSingleQuotes('a\\b\'c'));
        insert new Account(Name = 'a\\b\'c');
        Assert.areEqual(1, Database.query('SELECT Id FROM Account WHERE Name LIKE \'a\\\\b%\'').size());
        Assert.areEqual(1, Database.query('SELECT Id FROM Account WHERE Name = \'' + String.escapeSingleQuotes('a\\b\'c Triggered') + '\'').size());
    }

    @IsTest
    static void errorRules() {
        Assert.areEqual('Divide by 0', error(0));
        Assert.areEqual('Divide by 0', error(1));
        Assert.areEqual('List index out of bounds: 1', error(2));
        Assert.areEqual('Unexpected character (\'b\' (code 98)): was expecting double-quote to start field name at [line:1, column:3]', error(3));
        Assert.areEqual('Unexpected character (\'2\' (code 50)): was expecting comma to separate ARRAY entries at [line:1, column:5]', error(4));
        Assert.areEqual('Malformed JSON: Expected \'{\' at the beginning of object', error(5));
        Assert.isTrue(error(6).startsWith('Invalid regex: Unclosed group near index 1'));
        Assert.areEqual('The type CoverageWide10MTest.Color does not have an enum value BLUE at [line:1, column:2]', error(7));
        Assert.areEqual(Color.GREEN, ((List<Color>) JSON.deserialize('["GREEN"]', List<Color>.class))[0]);
        Assert.areEqual('Script-thrown exception', new DmlException(new TypeException('c')).getMessage());
        MyException m = new MyException(new TypeException('c'));
        Assert.areEqual('Script-thrown exception', m.getMessage());
        Assert.areEqual('c', m.getCause().getMessage());
    }

    @IsTest
    static void setWhileIterating() {
        List<Integer> a = new List<Integer>{1, 2, 3};
        for (Integer x : a) { if (x == 1) a.set(2, 9); }
        Assert.areEqual(9, a[2]);
        a.add(0, 0);
        Assert.areEqual(0, a[0]);
    }
}
