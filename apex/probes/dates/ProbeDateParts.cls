@IsTest
private class ProbeDateParts {
    @IsTest
    static void check() {
        Date d = Date.newInstance(2024, 3, 15);
        Assert.areEqual(2024, d.year(), 'areEqual(2024, d.year())');
        Assert.areEqual(3, d.month(), 'areEqual(3, d.month())');
        Assert.areEqual(15, d.day(), 'areEqual(15, d.day())');
    }
}
