@IsTest
private class ProbeDtDateGmt {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(2024, 6, 5, 13, 45, 30);
        Assert.areEqual(Date.newInstance(2024, 6, 5), dt.dateGmt(), 'areEqual(Date.newInstance(2024, 6, 5), dt.dateGmt())');
    }
}
