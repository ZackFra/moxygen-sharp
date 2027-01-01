@IsTest
private class ProbeClsSuperCtor {
    @IsTest
    static void check() {
        Assert.areEqual(11, new ProbeKid(10).total(), 'areEqual(11, new ProbeKid(10).total())');
    }
}
