@IsTest
private class CoverageDmlOptionsTest {
    @IsTest
    static void assignmentRuleOptionsStillInsert() {
        Account assigned = CoverageDmlOptions.insertWithDefaultAssignmentRule('DmlRule');
        Account stored = [SELECT Id, Name FROM Account WHERE Id = :assigned.Id];
        Assert.areEqual('DmlRule Triggered', stored.Name, 'setOptions insert');
        Assert.isTrue(assigned.getOptions().assignmentRuleHeader.useDefaultRule, 'stored options');

        Account inserted = CoverageDmlOptions.insertWithOptions('DmlInsert');
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Id = :inserted.Id].size(), 'Database.insert options');
        Assert.isTrue(inserted.getOptions().assignmentRuleHeader.useDefaultRule, 'insert options assigned');
    }
}
