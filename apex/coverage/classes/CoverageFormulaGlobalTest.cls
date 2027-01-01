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

    @IsTest
    static void organizationProfileAndRoleGlobalsEvaluate() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Setup Globals';
        insert record;

        Organization org = [SELECT Id, Name, FiscalYearStartMonth FROM Organization LIMIT 1];
        Id profileId = UserInfo.getProfileId();
        Profile profile = [SELECT Id, Name FROM Profile WHERE Id = :profileId LIMIT 1];
        Id roleId = UserInfo.getUserRoleId();
        UserRole role = [SELECT Id, Name FROM UserRole WHERE Id = :roleId LIMIT 1];

        Assert.areEqual(org.Name, record.OrgName__c, 'in-memory organization name');
        Assert.areEqual(profile.Name, record.ProfileName__c, 'in-memory profile name');
        Assert.areEqual(role.Name, record.UserRoleName__c, 'in-memory user role name');

        CoverageFormula__c found = [SELECT OrgName__c, OrgId__c, OrgFiscalMonth__c, LowerOrgName__c, ProfileName__c, ProfileId__c, LowerProfileName__c, UserRoleName__c, UserRoleId__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(org.Name, found.OrgName__c, 'organization name');
        Assert.areEqual(UserInfo.getOrganizationId().to15(), found.OrgId__c, 'organization id');
        Assert.areEqual(org.FiscalYearStartMonth, found.OrgFiscalMonth__c, 'organization fiscal month');
        Assert.areEqual(org.Name, found.LowerOrgName__c, 'lowercase organization global');
        Assert.areEqual(profile.Name, found.ProfileName__c, 'profile name');
        Assert.areEqual(UserInfo.getProfileId().to15(), found.ProfileId__c, 'profile id');
        Assert.areEqual(profile.Name, found.LowerProfileName__c, 'lowercase profile global');
        Assert.areEqual(role.Name, found.UserRoleName__c, 'user role name');
        Assert.areEqual(UserInfo.getUserRoleId().to15(), found.UserRoleId__c, 'user role id');
        Assert.areEqual(org.Name, found.get('OrgName__c'), 'dynamic organization formula read');
        Assert.areEqual(profile.Name, found.get('ProfileName__c'), 'dynamic profile formula read');
        Assert.areEqual(role.Name, found.get('UserRoleName__c'), 'dynamic user role formula read');
    }

    @IsTest
    static void todayAndNowUseTheRuntimeClock() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Clock';
        insert record;

        Datetime before = Datetime.now();
        CoverageFormula__c found = [SELECT TodayDate__c, TomorrowDate__c, LowerTodayDate__c, NowStamp__c, LowerNowStamp__c, TimeNow__c, LowerTimeNow__c FROM CoverageFormula__c WHERE Id = :record.Id];
        // Formula getters re-evaluate NOW() and TIMENOW() on read, so capture those values before the end of the window.
        Datetime nowStamp = found.NowStamp__c;
        Datetime lowerNowStamp = found.LowerNowStamp__c;
        Time timeNow = found.TimeNow__c;
        Time lowerTimeNow = found.LowerTimeNow__c;
        Datetime after = Datetime.now();

        Assert.areEqual(Date.today(), found.TodayDate__c, 'today matches the runtime date');
        Assert.areEqual(Date.today().addDays(1), found.TomorrowDate__c, 'today plus one day');
        Assert.areEqual(Date.today(), found.LowerTodayDate__c, 'lowercase today');
        Assert.areEqual(Date.today(), record.TodayDate__c, 'in-memory today');
        Assert.isNotNull(nowStamp, 'now is present');
        Assert.isTrue(nowStamp >= before && nowStamp <= after, 'now matches the runtime datetime');
        Assert.isTrue(lowerNowStamp >= before && lowerNowStamp <= after, 'lowercase now matches the runtime datetime');
        Assert.isNotNull(timeNow, 'timenow is present');
        Assert.isTrue(timeNow >= before.timeGmt() && timeNow <= after.timeGmt() || before.timeGmt() > after.timeGmt(), 'timenow matches the runtime GMT time');
        Assert.isTrue(lowerTimeNow >= before.timeGmt() && lowerTimeNow <= after.timeGmt() || before.timeGmt() > after.timeGmt(), 'lowercase timenow matches the runtime GMT time');
        Assert.areEqual(timeNow.hour(), record.TimeNow__c.hour(), 'in-memory timenow hour');
    }

    @IsTest
    static void setupHierarchyCustomSettingEvaluates() {
        CoverageFormula__c blank = new CoverageFormula__c();
        blank.Name = 'Setup Blank';
        insert blank;
        Assert.areEqual(null, blank.SetupFlag__c, 'missing hierarchy setting stays blank');

        CoverageSetting__c setting = new CoverageSetting__c();
        setting.Name = 'Org';
        setting.Flag__c = 'On';
        insert setting;

        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Setup';
        insert record;

        Assert.areEqual('On', record.SetupFlag__c, 'in-memory hierarchy setting flag');
        Assert.areEqual(CoverageSetting__c.getInstance().Flag__c, record.SetupFlag__c, 'setup matches stored custom setting');

        CoverageFormula__c found = [SELECT SetupFlag__c, LowerSetupFlag__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('On', found.SetupFlag__c, 'hierarchy setting flag');
        Assert.areEqual('On', found.LowerSetupFlag__c, 'lowercase setup global');
        Assert.areEqual('On', found.get('SetupFlag__c'), 'dynamic setup formula read');

        setting.Flag__c = 'Off';
        update setting;

        CoverageFormula__c updated = [SELECT SetupFlag__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual('Off', updated.SetupFlag__c, 'setup follows updated hierarchy setting');
    }
}
