@IsTest
private class ProbeDmlTestSetup {
    @IsTest
    static void check() {
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name = 'Setup'], 'areEqual(1, [SELECT COUNT() FROM Account WHERE Name = \'Setup\'])');
    }


}
