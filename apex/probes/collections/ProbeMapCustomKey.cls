@IsTest
private class ProbeMapCustomKey {
    @IsTest
    static void check() {
        Map<Key, String> m = new Map<Key, String>();
        m.put(new Key(1), 'one');
        Assert.areEqual('one', m.get(new Key(1)), 'areEqual(\'one\', m.get(new Key(1)))');
    }

    class Key {
        Integer v;
        public Key(Integer v) { this.v = v; }
        public Boolean equals(Object o) { return o instanceof Key && ((Key) o).v == v; }
        public Integer hashCode() { return v; }
    }
}
