@IsTest
private class ProbeJsonNested {
    @IsTest
    static void check() {
        Wrapper o = (Wrapper) JSON.deserialize('{"items":[{"v":1},{"v":2}]}', Wrapper.class);
        Assert.areEqual(2, o.items[1].v, 'areEqual(2, o.items[1].v)');
    }

    class Wrapper { public List<Inner> items; }
    class Inner { public Integer v; }
}
