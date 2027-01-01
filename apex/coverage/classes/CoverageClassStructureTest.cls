@IsTest
private class CoverageClassStructureTest {
    public enum csKind { FORMAT, PLAIN }

    public interface csMaker {
        csMaker csmake();
        SObject csrecord();
        String cslabel();
    }

    public virtual class csBaseMaker {
        public String cslabel() { return 'base'; }
        protected virtual String cswho() { return 'base'; }
    }

    public virtual class csMidMaker extends csBaseMaker implements csMaker {
        public csMidMaker csmake() { return this; }
        public Account csrecord() { return new Account(Name = 'made'); }
        public virtual override String cswho() { return 'mid'; }
    }

    public class csLeafMaker extends csMidMaker {
        public override String cswho() { return 'leaf'; }
    }

    public virtual class csRootError extends Exception {}
    public class csChildError extends csRootError {}

    public class csHolder {
        public String base;
        public String csstored { get { return csstored; } }
        public String cscomputed { get { return 'c'; } set; }
        public csHolder(String value) { base = value; }
    }

    public static csFactory csFactory = new csFactory();
    public class csFactory {
        public static String cstag() { return 'static'; }
        public String csmake() { return 'made'; }
    }

    private static String csnameOf(Account a) { return a.Name; }
    private static String csecho(String s) { return s; }

    @IsTest
    static void nestedConstructorsAndMaps() {
        final String name = 'N';
        Assert.areEqual('N', csnameOf(new Account(Name = csecho(name))));
        List<Account> rows = new List<Account>{ new Account(Name = csecho('a')), new Account(Name = csecho('b')) };
        Assert.areEqual('b', rows[1].Name);
        Map<String, List<Account>> nested = new Map<String, List<Account>>{
            'k' => new List<Account>{ new Account(Name = csecho('m')) },
            'j' => new List<Account>()
        };
        Assert.areEqual('m', nested.get('k')[0].Name);
        Assert.isTrue(name == 'n'); // a == b in a comment
        Assert.areEqual('x == y', 'x == y');
        Assert.areEqual(csKind.FORMAT, csKind.valueOf('FORMAT'));
    }

    @IsTest
    static void hierarchy() {
        csMaker m = new csLeafMaker();
        Assert.areEqual('base', m.cslabel());
        Assert.areEqual('made', (String) m.csrecord().get('Name'));
        Assert.isTrue(m.csmake() != null);
        csBaseMaker b = new csLeafMaker();
        Assert.areEqual('leaf', b.cswho());
        Assert.areEqual('boom', new csChildError('boom').getMessage());
    }

    @IsTest
    static void membersAndLocals() {
        csHolder h = new csHolder('v');
        Assert.areEqual('v', h.base);
        h.csstored = 's';
        Assert.areEqual('s', h.csstored);
        h.cscomputed = 'z';
        Assert.areEqual('c', h.cscomputed);
        csHolder empty;
        Assert.isTrue(empty == null);
        Assert.areEqual('made', csFactory.csmake());
        Assert.areEqual('static', csFactory.cstag());
        Account a = new Account();
        Assert.areEqual('Account', String.valueOf(a.getSObjectType()));
    }
}
