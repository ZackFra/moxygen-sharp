@IsTest
private class ProbeClsMultiInterface {
    @IsTest
    static void check() {
        Both b = new Both();
        Assert.areEqual(3, ((One) b).one() + ((Two) b).two(), 'areEqual(3, ((One) b).one() + ((Two) b).two())');
    }

    interface One { Integer one(); }
    interface Two { Integer two(); }
    class Both implements One, Two {
        public Integer one() { return 1; }
        public Integer two() { return 2; }
    }
}
