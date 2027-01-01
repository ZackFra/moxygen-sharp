@IsTest
private class CoverageFormulaGlobalTest {
    @IsTest
    static void userAndLabelGlobalsEvaluate() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Globals';
        insert record;

        Assert.areEqual(UserInfo.getFirstName(), record.UserFirstName__c, 'in-memory user first name');
        Assert.areEqual(Label.CoverageGreeting, record.LabelGreeting__c, 'in-memory custom label');

        CoverageFormula__c found = [SELECT UserFirstName__c, UserLastName__c, UserId__c, LabelGreeting__c, LowerUserFirstName__c, LowerLabelGreeting__c, MissingCustomLabel__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(UserInfo.getFirstName(), found.UserFirstName__c, 'current user first name');
        Assert.areEqual(UserInfo.getLastName(), found.UserLastName__c, 'current user last name');
        Assert.areEqual(UserInfo.getUserId().to15(), found.UserId__c, 'current user id');
        Assert.areEqual(Label.CoverageGreeting, found.LabelGreeting__c, 'custom label');
        Assert.areEqual(UserInfo.getFirstName(), found.LowerUserFirstName__c, 'lowercase user global');
        Assert.areEqual(Label.CoverageGreeting, found.LowerLabelGreeting__c, 'lowercase label global');
        Assert.areEqual(null, found.MissingCustomLabel__c, 'missing label stays blank');
        Assert.areEqual(UserInfo.getFirstName(), found.get('UserFirstName__c'), 'dynamic user formula read');
        Assert.areEqual(Label.CoverageGreeting, found.get('LabelGreeting__c'), 'dynamic label formula read');
    }
}
