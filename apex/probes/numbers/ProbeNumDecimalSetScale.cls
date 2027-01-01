@IsTest
private class ProbeNumDecimalSetScale {
    @IsTest
    static void check() {
        Decimal d = 3.14159;
        Assert.areEqual(3.14, d.setScale(2), 'areEqual(3.14, d.setScale(2))');
        Assert.areEqual(2, d.setScale(2).scale(), 'areEqual(2, d.setScale(2).scale())');
    }
}
