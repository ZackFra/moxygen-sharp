@IsTest
private class ProbeNumIncrement {
    @IsTest
    static void check() {
        Integer i = 5;
        i++;
        i += 2;
        i *= 2;
        i -= 1;
        Assert.areEqual(15, i, 'areEqual(15, i)');
    }
}
