@IsTest
private class ProbeDmlTestSetup {
    @IsTest
    static void check() {
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE Name = 'Setup'], 'areEqual(1, [SELECT COUNT() FROM Account WHERE Name = \'Setup\'])');
    }

    @TestSetup
    static void makeData() { insert new Account(Name = 'Setup'); }
}
