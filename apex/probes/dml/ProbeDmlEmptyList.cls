@IsTest
private class ProbeDmlEmptyList {
    @IsTest
    static void check() {
        insert new List<Account>();
        Assert.areEqual(0, [SELECT COUNT() FROM Account], 'areEqual(0, [SELECT COUNT() FROM Account])');
    }
}
