@IsTest
private class CoverageCovarianceTest {
    public virtual class CvShape { public virtual String cvName() { return 'shape'; } }
    public class CvSquare extends CvShape { public override String cvName() { return 'square'; } }
    public class CvCircle extends CvShape { public override String cvName() { return 'circle'; } }
    public interface CvNamed { String cvLabel(); }
    public class CvTag implements CvNamed { public String cvLabel() { return 'tag'; } }

    abstract class CvStep { abstract String cvStep(); String cvRun() { return cvStep() + '!'; } }
    class CvGo extends CvStep { override String cvStep() { return 'go'; } }

    public class CvRange implements Iterable<Integer> {
        public Iterator<Integer> iterator() { return new CvRangeIt(); }
    }

    public class CvRangeIt implements Iterator<Integer> {
        Integer at = 0;
        public Boolean hasNext() { return at < 3; }
        public Integer next() { at++; return at; }
    }

    public class CvBoth implements Iterable<String>, Iterator<String> {
        Integer at = 0;
        public Iterator<String> iterator() { return this; }
        public Boolean hasNext() { return at < 2; }
        public String next() { at++; return 'x'; }
    }

    public interface CvRanked extends Comparable { Integer cvRank(); }
    public class CvIndirect implements CvRanked {
        Integer n;
        public CvIndirect(Integer n) { this.n = n; }
        public Integer cvRank() { return n; }
        public Integer compareTo(Object o) { return n - ((CvIndirect) o).n; }
    }

    public class CvDirect implements CvRanked, Comparable {
        Integer n;
        public CvDirect(Integer n) { this.n = n; }
        public Integer cvRank() { return n; }
        public Integer compareTo(Object o) { return n - ((CvDirect) o).n; }
    }

    List<Object> cvHeld = new List<String>{ 'held' };

    static Integer cvCount(List<Object> items) { return items.size(); }
    static Integer cvShapes(List<CvShape> items) { return items.size(); }
    static Integer cvEntries(Map<String, Object> items) { return items.size(); }
    static List<SObject> cvRows() { return new List<Account>{ new Account(Name = 'r') }; }
    static List<Object> cvWords() { return new List<String>{ 'w' }; }

    @IsTest
    static void upcastKeepsIdentity() {
        List<Account> rows = new List<Account>();
        List<SObject> view = rows;
        view.add(new Account(Name = 'a'));
        Assert.areEqual(1, rows.size());
        rows.add(new Account(Name = 'b'));
        Assert.areEqual(2, view.size());
        view[0] = new Account(Name = 'c');
        Assert.areEqual('c', rows[0].Name);
        Assert.isTrue(rows === view);
        List<Account> back = (List<Account>) view;
        Assert.isTrue(back === rows);
        view.remove(0);
        Assert.areEqual(1, rows.size());
        view.clear();
        Assert.areEqual(0, rows.size());
        Assert.areEqual(Account.SObjectType, view.getSObjectType());
    }

    @IsTest
    static void storeAndCastChecks() {
        List<SObject> view = new List<Account>();
        Boolean stored = false;
        try { view.add(new Contact(LastName = 'c')); } catch (TypeException e) { stored = true; }
        Assert.isTrue(stored);
        Boolean casted = false;
        try { List<Contact> c = (List<Contact>) view; } catch (TypeException e) { casted = true; }
        Assert.isTrue(casted);
        List<SObject> copy = view.clone();
        Boolean copied = false;
        try { List<Contact> c = (List<Contact>) copy; } catch (TypeException e) { copied = true; }
        Assert.isTrue(copied);

        List<Object> words = new List<String>();
        Boolean wrong = false;
        try { words.add(1); } catch (TypeException e) { wrong = true; }
        Assert.isTrue(wrong);

        List<SObject> loose = new List<SObject>{ new Account() };
        List<Account> narrowed = (List<Account>) loose;
        narrowed.add(new Account());
        Assert.areEqual(2, loose.size());
    }

    @IsTest
    static void instanceOfCollections() {
        Object o = new List<Account>();
        Assert.isTrue(o instanceof List<SObject>);
        Assert.isTrue(o instanceof List<Account>);
        Assert.isFalse(o instanceof List<Contact>);
        Boolean anyList = o instanceof List<Object>;
        Assert.isTrue(anyList);
        Map<String, Object> holder = new Map<String, Object>();
        holder.put('k', new Map<String, String>());
        Assert.isTrue(holder.get('k') instanceof Map<String, Object>);
        Assert.isFalse(holder.get('k') instanceof Map<String, Integer>);
        Assert.isTrue(holder.get('k') instanceof Map<String, String> && !(o instanceof List<Contact>));
    }

    @IsTest
    static void userHierarchies() {
        List<CvShape> shapes = new List<CvSquare>{ new CvSquare() };
        Assert.areEqual('square', shapes[0].cvName());
        List<CvSquare> squares = (List<CvSquare>) shapes;
        Assert.areEqual(1, squares.size());
        Assert.areEqual(1, cvShapes(squares));
        Boolean wrong = false;
        try { shapes.add(new CvCircle()); } catch (TypeException e) { wrong = true; }
        Assert.isTrue(wrong);
        List<CvNamed> named = new List<CvTag>{ new CvTag() };
        Assert.areEqual('tag', named[0].cvLabel());
        Assert.areEqual('go!', new CvGo().cvRun());
    }

    @IsTest
    static void argumentsReturnsAndFields() {
        Assert.areEqual(2, cvCount(new List<Integer>{ 1, 2 }));
        Assert.areEqual(1, cvCount(new List<Account>{ new Account() }));
        Assert.areEqual(1, cvEntries(new Map<String, String>{ 'k' => 'v' }));
        List<Account> rows = cvRows();
        Assert.areEqual('r', rows[0].Name);
        List<String> words = (List<String>) cvWords();
        Assert.areEqual('w', words[0]);
        Assert.areEqual('held', new CoverageCovarianceTest().cvHeld[0]);
        List<Object> later;
        later = words;
        Assert.areEqual(1, later.size());
        Boolean pick = true;
        List<Object> chosen = pick ? words : new List<Object>();
        Assert.areEqual(1, chosen.size());
        List<List<Object>> nested = new List<List<Object>>();
        nested.add(words);
        Assert.areEqual('w', nested[0][0]);
        Map<String, List<Object>> grouped = new Map<String, List<Object>>();
        grouped.put('g', words);
        Assert.areEqual(1, grouped.get('g').size());
        List<Decimal> amounts = new List<Integer>{ 3 };
        Assert.areEqual(3, amounts[0]);
    }

    @IsTest
    static void maps() {
        Map<String, String> source = new Map<String, String>{ 'k' => 'v' };
        Map<String, Object> view = source;
        view.put('j', 'w');
        Assert.areEqual('w', source.get('j'));
        Map<String, String> back = (Map<String, String>) view;
        Assert.areEqual('v', back.get('k'));
        Boolean wrong = false;
        try { view.put('n', 1); } catch (TypeException e) { wrong = true; }
        Assert.isTrue(wrong);
        view.remove('j');
        Assert.areEqual(1, source.size());

        Account a = new Account(Name = 'x');
        insert a;
        Map<Id, Account> byId = new Map<Id, Account>();
        byId.putAll([SELECT Id, Name FROM Account WHERE Id = :a.Id]);
        Map<Id, SObject> records = byId;
        Assert.areEqual(a.Id, records.values()[0].get('Id'));
    }

    @IsTest
    static void iterables() {
        Integer n = 0;
        Iterable<String> fromList = new List<String>{ 'a', 'b' };
        for (String s : fromList) n++;
        Assert.areEqual(2, n);
        Iterable<String> fromSet = new Set<String>{ 'a' };
        Assert.areEqual('a', fromSet.iterator().next());
        Integer total = 0;
        for (Integer i : new CvRange()) total += i;
        Assert.areEqual(6, total);
        String joined = '';
        for (String s : new CvBoth()) joined += s;
        Assert.areEqual('xx', joined);
        Iterator<Integer> it = new CvRangeIt();
        Assert.areEqual(1, it.next());
    }

    @IsTest
    static void indirectComparable() {
        List<CvIndirect> items = new List<CvIndirect>{ new CvIndirect(2), new CvIndirect(1) };
        Boolean failed = false;
        try { items.sort(); } catch (ListException e) { failed = true; }
        Assert.isTrue(failed);
        List<CvRanked> ranked = new List<CvRanked>{ new CvDirect(2), new CvDirect(1) };
        ranked.sort();
        Assert.areEqual(1, ranked[0].cvRank());
    }

    @IsTest
    static void reflection() {
        Assert.isNull(Type.forName('NoSuchCoverageClass'));
        Assert.isNull(Type.forName('Schema', 'Account'));
        Assert.areEqual('Account', Type.forName('Schema.Account').getName());
        Assert.areEqual('System.HttpRequest', Type.forName('HttpRequest').getName());
        Assert.areEqual('Schema.DescribeSObjectResult', Type.forName('Schema', 'DescribeSObjectResult').getName());
        Assert.isNotNull(Type.forName('', 'CoverageCovarianceHost.CvMade'));
        Assert.isNotNull(Type.forName(null, 'CoverageCovarianceHost.CvMade'));

        Type inner1 = Type.forName('CoverageCovarianceHost.CvMade');
        Assert.areEqual('CoverageCovarianceHost.CvMade', inner1.getName());
        Assert.areEqual('CoverageCovarianceHost.CvMade', CoverageCovarianceHost.CvMade.class.getName());
        Assert.isInstanceOfType(inner1.newInstance(), CoverageCovarianceHost.CvMade.class);

        List<Account> rows = (List<Account>) Type.forName('List<Account>').newInstance();
        Assert.areEqual(0, rows.size());
        Map<String, Integer> counts = (Map<String, Integer>) Type.forName('Map<String,Integer>').newInstance();
        Assert.areEqual(0, counts.size());
        Assert.isNull(Type.forName('List<NoSuchCoverageClass>'));

        Integer refused = 0;
        try { Type.forName('CoverageCovarianceHost.CvAbstract').newInstance(); } catch (TypeException e) { refused++; }
        try { Type.forName('CoverageCovarianceHost.CvNeedsArg').newInstance(); } catch (TypeException e) { refused++; }
        Assert.areEqual(2, refused);
    }
}
