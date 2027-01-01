@IsTest
private class P2OopEquals {
    @IsTest
    static void check() {
        Assert.isTrue(new V(1).equals(new V(1)), 'new V(1).equals(new V(1))');
        Assert.isTrue(new V(1) == new V(1), 'new V(1) == new V(1)');
        Assert.isFalse(new V(1) === new V(1), 'new V(1) === new V(1)');
    }

    class V {
        Integer n; V(Integer n) { this.n = n; }
        public Boolean equals(Object o) { return o instanceof V && ((V) o).n == n; }
        public Integer hashCode() { return n; }
    }
}
