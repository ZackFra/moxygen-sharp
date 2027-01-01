@IsTest
private class ProbeDateValueOf {
    @IsTest
    static void check() {
        Assert.areEqual(Date.newInstance(2024, 7, 4), Date.valueOf('2024-07-04'), 'areEqual(Date.newInstance(2024, 7, 4), Date.valueOf(\'2024-07-04\'))');
    }
}
