@IsTest
private class CoverageIteratorCompatTest {
    class Counter implements Iterator<String>, Iterable<String> {
        Integer n = 0;
        public Boolean hasNext() { return n < 2; }
        public String next() { n++; return 'v' + n; }
        public Iterator<String> iterator() { return this; }
    }

    class Only implements Iterable<String> {
        public Iterator<String> iterator() { return new Counter(); }
    }

    virtual class Base implements Iterable<Object> {
        protected Iterator<Object> iterator;
        Base(Iterator<Object> it) { iterator = it; }
        public Iterator<Object> iterator() { return iterator; }
        public virtual Boolean ready() { return iterator.hasNext(); }
    }

    class Derived extends Base {
        private Iterator<Object> iterator;
        Derived(Iterator<Object> it) { super(it); this.iterator = null; }
        public override Boolean ready() { return iterator == null && super.ready(); }
    }

    @IsTest
    static void typedIteratorsAreObjectIterators() {
        Object builtin = new List<Account>{ new Account(Name = 'A') }.iterator();
        Assert.isTrue(builtin instanceof Iterator<Object>);
        Assert.areEqual('A', ((Account) ((Iterator<Object>) builtin).next()).Name);
        Object custom = new Counter();
        Assert.isTrue(custom instanceof Iterator<Object>);
        Assert.areEqual('v1', ((Iterator<Object>) custom).next());
        Object only = new Only();
        Assert.isFalse(only instanceof Iterator<Object>);
        Assert.isTrue(only instanceof Iterable<Object>);
        Assert.areEqual('v1', ((Iterable<Object>) only).iterator().next());
    }

    @IsTest
    static void hiddenFieldKeepsItsOwnStorage() {
        Assert.isTrue(new Derived(new List<Object>{ 1 }.iterator()).ready());
    }
}
