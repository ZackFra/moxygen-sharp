@IsTest
private class ProbeNumIntegerDivision {
    @IsTest
    static void check() {
        Integer a = 7;
        Integer b = 2;
        Integer q = a / b;
        Assert.areEqual(3, q, 'areEqual(3, q)');
    }
}
