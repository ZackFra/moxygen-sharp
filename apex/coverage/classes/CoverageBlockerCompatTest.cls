@IsTest
private class CoverageBlockerCompatTest {
    enum Shade { LIGHT, DARK }

    class Factory {
        Boolean ready = true;
    }

    static Factory Test = new Factory();

    class Holder {
        Shade shade = Shade.DARK;
        Integer seed = compute();
        final Integer doubled = seed * 2;
        Integer compute() { return 21; }
    }

    class Sample {}

    class Provider {
        public Sample sample {
            get { return (Sample) Sample.class.newInstance(); }
        }
    }

    @IsTest
    static void acceptsObjectAssertMessages() {
        List<String> names = new List<String>{ 'a' };
        Assert.areEqual(1, names.size(), names);
        Assert.areNotEqual(2, names.size(), names);
        Assert.isTrue(true, names);
        Assert.isFalse(false, names);
        Assert.isNull(null, names);
        Assert.isNotNull(names, names);
        System.assertEquals(1, names.size(), names);
        System.assertNotEquals(2, names.size(), names);
    }

    @IsTest
    static void readsEnumsThroughSafeNavigation() {
        Holder h = new Holder();
        Assert.areEqual('DARK', h.shade?.name());
        Assert.isTrue(h.shade?.name().contains('AR'));
        Assert.areEqual(1, h.shade?.ordinal());
    }

    @IsTest
    static void runsInstanceInitializer() {
        Assert.areEqual(42, new Holder().doubled);
    }

    @IsTest
    static void reachesSystemTestPastField() {
        Assert.isTrue(System.Test.isRunningTest());
        Assert.isTrue(Test.ready);
    }

    @IsTest
    static void castsWholeChain() {
        Account a = new Account(Name = 'Acme', AnnualRevenue = 10);
        Map<String, SObject> byKey = new Map<String, SObject>{ 'k' => a };
        List<SObject> rows = new List<SObject>{ a };
        Decimal revenue = (Decimal) byKey.get('k').get('AnnualRevenue');
        Assert.areEqual(10, revenue);
        String safeName = (String) byKey.get('k')?.get('Name');
        Assert.areEqual('Acme', safeName);
        SObject row = a;
        String optionalName = (String) row?.get('Name');
        Assert.areEqual('Acme', optionalName);
        String indexed = (String) rows[0].get('Name');
        Assert.areEqual('Acme', indexed);
    }

    @IsTest
    static void reusesLoopVariableName() {
        Integer total = 0;
        for (Integer n : new List<Integer>{ 1, 2 }) {
            total += n;
        }
        Integer n = 5;
        Assert.areEqual(8, total + n);
    }

    @IsTest
    static void keepsTypeNamedLikeProperty() {
        Assert.isNotNull(new Provider().sample);
    }
}
