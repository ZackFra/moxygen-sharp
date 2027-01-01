@IsTest
private class ProbeJsonNested {
    @IsTest
    static void check() {
        Outer o = (Outer) JSON.deserialize('{"items":[{"v":1},{"v":2}]}', Outer.class);
        Assert.areEqual(2, o.items[1].v, 'areEqual(2, o.items[1].v)');
    }

    class Outer { public List<Inner> items; }
    class Inner { public Integer v; }
}
