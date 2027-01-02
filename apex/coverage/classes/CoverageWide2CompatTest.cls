@IsTest
private class CoverageWide2CompatTest {
    class Wide2Exception extends Exception {}

    @IsTest static void userTriggerDispatcherClass() {
        Assert.areEqual('user', TriggerDispatcher.who());
    }

    @IsTest static void commentBeforeBreak() {
        Integer n = 0;
        while (n < 5) {
            n++;
            if (n == 2) {
                // reached end of object
                break;
            }
        }
        Assert.areEqual(2, n);
    }

    @IsTest static void privateMethodsOverrideImplicitly() {
        Assert.areEqual('mid/base', new CoverageImplicitMid().run());
        Assert.areEqual('leaf/leaf', new CoverageImplicitLeaf().run());
    }

    @IsTest static void numbers() {
        Decimal big = 1538783039073L;
        Assert.areEqual(1184747105, big.intValue());
        Decimal neg = -1538783039073L;
        Assert.areEqual(-1184747105, neg.intValue());
        Object o = '2.0';
        Assert.areEqual(2, Integer.valueOf(o));
        Assert.areEqual(2, Integer.valueOf('2.0'));
        Assert.areEqual(2L, Long.valueOf('2.0'));
        Boolean failed = false;
        try { Integer.valueOf('2.7'); } catch (TypeException e) { failed = true; }
        Assert.isTrue(failed);
    }

    @IsTest static void jsonAndRegex() {
        Assert.areEqual('{ }', JSON.serializePretty(new Map<String, Object>()));
        Assert.areEqual('[ ]', JSON.serializePretty(new List<Object>()));
        Assert.areEqual('"こんにちは <&>"', JSON.serialize('こんにちは <&>'));
        Assert.areEqual('"こんにちは"', JSON.serializePretty('こんにちは'));
        Assert.isTrue(Pattern.matches('[a\\_]+', 'a_'));
        Assert.isTrue(Pattern.matches('a\\_b', 'a_b'));
    }

    @IsTest static void textForms() {
        Assert.areEqual('Contact:{}', String.valueOf(new Contact()));
        Object a = new Account(Name = 'x');
        Assert.areEqual('Account:{Name=x}', String.valueOf(a));
        Object e = new Wide2Exception('m');
        Assert.areEqual('CoverageWide2CompatTest.Wide2Exception:[]: m', String.valueOf(e));
        Object n = new NullPointerException();
        Assert.areEqual('System.NullPointerException: Script-thrown exception', String.valueOf(n));
        List<AggregateResult> q = [SELECT COUNT(Id) c FROM Account];
        Assert.areEqual('(AggregateResult:{c=0})', String.valueOf(q));
        List<AggregateResult> d = Database.query('SELECT COUNT(Id) c FROM Account');
        System.assertEquals(q, d);
    }

    @IsTest static void errors() {
        List<String> l = new List<String>();
        String m;
        try { String s = l[7]; } catch (ListException e) { m = e.getMessage(); }
        Assert.areEqual('List index out of bounds: 7', m);
        Object o = 1L;
        try { Object x = (System.JSON) o; } catch (TypeException e) { m = e.getMessage(); }
        Assert.areEqual('Invalid conversion from runtime type Long to System.JSON', m);
    }

    @IsTest static void schemaAndSoql() {
        Boolean found = false;
        for (Schema.ChildRelationship r : CoverageTicket__c.SObjectType.getDescribe().getChildRelationships()) {
            if (r.getChildSObject() == Attachment.SObjectType) found = true;
        }
        Assert.isTrue(found);
        insert new Product2(Name = 'p', ProductCode = 'k');
        List<String> codes = new List<String>{ 'k' };
        Assert.areEqual(1, [SELECT Id FROM Product2 WHERE Product2.ProductCode IN :codes].size());
    }

    @IsTest static void typesAndKeys() {
        Map<Object, Integer> m = new Map<Object, Integer>();
        m.put(new Account(Name = 'a'), 1);
        Assert.isTrue(m.containsKey(new Account(Name = 'a')));
        Assert.isFalse(m.containsKey(new Account(Name = 'b')));
        Object i = (Id) '001000000000001';
        Assert.isTrue(i instanceof String);
        Assert.isTrue((String) i > '000');
        Assert.isTrue(Long.class.isAssignableFrom(Type.forName('Long')));
        Assert.isTrue(Double.class.isAssignableFrom(Long.class));
        Assert.isTrue(Long.class.isAssignableFrom(Integer.class));
        Assert.isFalse(Integer.class.isAssignableFrom(Long.class));
    }

    @IsTest static void parsing() {
        String s;
        String m;
        try { Decimal.valueOf(s); } catch (NullPointerException e) { m = e.getMessage(); }
        Assert.areEqual('Argument cannot be null.', m);
        m = null;
        try { Integer.valueOf(s); } catch (NullPointerException e) { m = e.getMessage(); }
        Assert.areEqual('Argument cannot be null.', m);
        Assert.isFalse(Boolean.valueOf('abc'));
        Assert.isTrue(Boolean.valueOf('TRUE'));
        Assert.areEqual(1.5, Decimal.valueOf('1.5'));
        Assert.isTrue(Datetime.class.isAssignableFrom(Date.class));
        Assert.isTrue(String.class.isAssignableFrom(Id.class));
    }
}
