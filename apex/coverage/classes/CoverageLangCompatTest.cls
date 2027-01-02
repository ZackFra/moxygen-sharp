@IsTest
private class CoverageLangCompatTest {
    enum CompatColor { CRIMSON, AZURE, JADE }

    class CompatException extends Exception {}

    class CompatChild extends CoverageLangCompatBatch {
        public Integer childValue;
        { childValue = 5; }
        public CompatChild() { super(twice(2)); }
    }

    class CompatBox {
        Integer hidden = 3;
        Integer seed;
        String label;

        CompatBox() { this(twice(3), 'box'); }
        CompatBox(Integer seed) { this(seed, 'plain'); }
        CompatBox(Integer seed, String label) {
            this.seed = seed;
            this.label = label;
        }

        Integer reveal() { return hidden; }

        public Integer clamped {
            get;
            set { clamped = value < 0 ? 0 : value; }
        }

        String lazy {
            get {
                if (lazy == null) {
                    lazy = 'loaded';
                }
                return this.lazy;
            }
            set;
        }

        public Integer doubled {
            get { return doubled * 2; }
            set { this.doubled = value; }
        }
    }

    class CompatInit {
        Integer order = 1;
        { order = order * 10; }
        { order = order + 2; }
    }

    static Integer sharedCount = 4;
    static Integer twice(Integer n) { return n * 2; }

    static String sameCheck(Object left, Object right) {
        return left === right ? 'same' : 'other';
    }

    @IsTest
    static void mapsRuntimeErrors() {
        String seen = '';
        List<Integer> empty = new List<Integer>();
        try { empty.get(0); } catch (ListException e) { seen += e.getTypeName() + ';'; }
        try { Integer v = empty[2]; } catch (ListException e) { seen += 'index;'; }
        Integer zero = 0;
        try { Integer r = 1 / zero; } catch (MathException e) { seen += e.getMessage() + ';'; }
        Object text = 'text';
        try { Integer i = (Integer) text; } catch (TypeException e) { seen += e.getTypeName() + ';'; }
        String missing = null;
        try { missing.length(); } catch (NullPointerException e) { seen += e.getMessage() + ';'; }
        CompatBox box = null;
        try { Integer h = box.hidden; } catch (NullPointerException e) { seen += e.getTypeName(); }
        Assert.areEqual('System.ListException;index;Divide by 0;System.TypeException;Attempt to de-reference a null object;System.NullPointerException', seen);
    }

    @IsTest
    static void genericCatchSeesMappedError() {
        Exception caught;
        Integer zero = 0;
        try {
            Integer r = 10 / zero;
        } catch (ListException e) {
            Assert.fail('wrong handler');
        } catch (Exception e) {
            caught = e;
        }
        Assert.areEqual('System.MathException', caught.getTypeName());
        Assert.areEqual('Divide by 0', caught.getMessage());
        Assert.isTrue(caught.getStackTraceString().contains('CoverageLangCompatTest.genericCatchSeesMappedError'));
        Assert.isNull(caught.getCause());
    }

    @IsTest
    static void exceptionCauseAndType() {
        CompatException first = new CompatException('first');
        Assert.isNull(first.getCause());
        CompatException second = new CompatException('second');
        second.initCause(first);
        try { second.initCause(new CompatException('ignored')); Assert.fail('cause already set'); } catch (TypeException e) { Assert.areEqual('Cause has already been set', e.getMessage()); }
        Assert.areEqual('first', second.getCause().getMessage());
        CompatException third = new CompatException('third', second);
        Assert.areEqual('second', third.getCause().getMessage());
        Assert.areEqual('CoverageLangCompatTest.CompatException', third.getTypeName());
        try {
            throw third;
        } catch (Exception e) {
            Assert.isTrue(e.getStackTraceString().startsWith('Class.CoverageLangCompatTest.exceptionCauseAndType: line '));
            Assert.areEqual('second', e.getCause().getMessage());
        }
    }

    @IsTest
    static void constructorsChainAndInitializersRun() {
        CompatBox box = new CompatBox();
        Assert.areEqual(6, box.seed);
        Assert.areEqual('box', box.label);
        Assert.areEqual(12, new CompatInit().order);
        Assert.areEqual(101, new CoverageLangCompatBatch().sharedTotal);
        CompatChild child = new CompatChild();
        Assert.areEqual(104, child.sharedTotal);
        Assert.areEqual(5, child.childValue);
        Assert.areEqual(42, CoverageLangCompatBatch.staticSeed);
        Assert.areEqual('ab', CoverageLangCompatBatch.staticLog);
    }

    @IsTest
    static void propertiesUseBackingStorage() {
        CompatBox box = new CompatBox(1);
        box.clamped = -5;
        Assert.areEqual(0, box.clamped);
        box.clamped = 8;
        Assert.areEqual(8, box.clamped);
        Assert.areEqual('loaded', box.lazy);
        box.lazy = 'set';
        Assert.areEqual('set', box.lazy);
        box.doubled = 4;
        Assert.areEqual(8, box.doubled);
    }

    @IsTest
    static void outerClassReachesInnerPrivates() {
        CompatBox box = new CompatBox(1);
        box.hidden = 11;
        Assert.areEqual(11, box.reveal());
    }

    @IsTest
    static void identifiersIgnoreCase() {
        String greeting = 'hi';
        Assert.areEqual('HI', GREETING.TOUPPERCASE());
        Assert.areEqual(2, Greeting.LENGTH());
        Assert.areEqual(8, TWICE(SHAREDCOUNT));
        Assert.areEqual(9, coveragelangcompatbatch.HELPERVALUE());
        CompatBox box = new CompatBox(7);
        Assert.areEqual(7, box.SEED);
        Assert.areEqual(3, BOX.REVEAL());
        Assert.areEqual(5, MATH.MAX(2, 5));
        Contact person = new Contact(LastName = 'Case');
        Assert.areEqual('Case', person.lastname);
    }

    @IsTest
    static void enumMethods() {
        CompatColor color = CompatColor.AZURE;
        Assert.areEqual('AZURE', color.name());
        Assert.areEqual(1, color.ordinal());
        Assert.areEqual(3, CompatColor.values().size());
        Assert.areEqual(CompatColor.JADE, CompatColor.valueOf('jade'));
        Assert.areEqual(3, CoverageLangCompatBatch.CompatPhase.values().size());
        Assert.areEqual(2, CoverageLangCompatBatch.CompatPhase.valueOf('FINISHED').ordinal());
        Assert.areEqual('HALF_UP', RoundingMode.valueOf('HALF_UP').name());
        Boolean missing = false;
        try { CompatColor.valueOf('MAUVE'); } catch (NoSuchElementException e) { missing = true; }
        Assert.isTrue(missing);
    }

    @IsTest
    static void exactEquality() {
        Account a = new Account(Name = 'A');
        Account b = new Account(Name = 'A');
        Account c = a;
        Assert.isTrue(a === c && a !== b);
        Assert.isFalse(a === b || c !== a);
        Assert.areEqual('same', sameCheck(a, c));
        Assert.areEqual('other', sameCheck(a, b));
        String lower = 'abc';
        Assert.isTrue(lower == 'ABC');
        Assert.isFalse(lower === 'ABC');
        Assert.isTrue(lower === 'abc');
        CompatBox none = null;
        Assert.isTrue(none === null);
        List<Account> rows = new List<Account>{ a };
        if (rows.get(0) === (Account) c) {
            Assert.isTrue(rows[0] !== b);
        } else {
            Assert.fail('expected same reference');
        }
    }

    @IsTest
    static void batchAcceptsTypedScope() {
        insert new Contact(LastName = 'LangCompat');
        Test.startTest();
        Database.executeBatch(new CoverageLangCompatBatch(), 50);
        Test.stopTest();
        Contact row = [SELECT Phone FROM Contact WHERE LastName = 'LangCompat'];
        Assert.areEqual('555', row.Phone);
    }
}
