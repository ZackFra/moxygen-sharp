@IsTest
private class ProbeClsInterfaceExtends {
    @IsTest
    static void check() {
        Child c = new Impl();
        Assert.areEqual('ab', c.a() + c.b(), 'areEqual(\'ab\', c.a() + c.b())');
    }

    interface Parent { String a(); }
    interface Child extends Parent { String b(); }
    class Impl implements Child {
        public String a() { return 'a'; }
        public String b() { return 'b'; }
    }
}
