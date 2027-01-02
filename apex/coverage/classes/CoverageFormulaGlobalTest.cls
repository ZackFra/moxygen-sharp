@IsTest
private class CoverageFormulaGlobalTest {
    @IsTest
    static void userAndLabelGlobalsEvaluate() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Globals';
        insert record;

        Formula.recalculateFormulas(new List<SObject>{ record });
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
    static void defaultNamespaceLabelsEvaluate() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Namespaced Labels';
        insert record;

        Assert.areEqual(Label.CoverageGreeting, Label.c.CoverageGreeting, 'apex default namespace label');
        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual(Label.CoverageGreeting, record.LabelNamespaceGreeting__c, 'in-memory namespaced label');

        CoverageFormula__c found = [SELECT LabelNamespaceGreeting__c, LowerLabelNamespaceGreeting__c, OtherNamespaceLabel__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(Label.CoverageGreeting, found.LabelNamespaceGreeting__c, 'default namespace label formula');
        Assert.areEqual(Label.CoverageGreeting, found.LowerLabelNamespaceGreeting__c, 'lowercase default namespace label formula');
        Assert.areEqual(null, found.OtherNamespaceLabel__c, 'unknown label namespace stays blank');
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

        Formula.recalculateFormulas(new List<SObject>{ record });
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
        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual(Date.today(), record.TodayDate__c, 'in-memory today');
        Assert.isNotNull(nowStamp, 'now is present');
        // Queried formula datetimes come back in whole seconds.
        Datetime floor = Datetime.newInstance(before.getTime() - before.millisecond());
        Assert.isTrue(nowStamp >= floor && nowStamp <= after, 'now matches the runtime datetime');
        Assert.isTrue(lowerNowStamp >= floor && lowerNowStamp <= after, 'lowercase now matches the runtime datetime');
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
        Formula.recalculateFormulas(new List<SObject>{ blank });
        Assert.areEqual(null, blank.SetupFlag__c, 'missing hierarchy setting stays blank');

        CoverageSetting__c setting = new CoverageSetting__c();
        setting.Name = 'Org';
        setting.Flag__c = 'On';
        insert setting;

        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Setup';
        insert record;

        Formula.recalculateFormulas(new List<SObject>{ record });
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

    @IsTest
    static void setupIgnoresOrdinaryCustomObjectAndListSetting() {
        Invoice__c invoice = new Invoice__c();
        invoice.Name = 'Stored Invoice';
        invoice.Status__c = 'Open';
        insert invoice;

        CoverageListSetting__c listSetting = new CoverageListSetting__c();
        listSetting.Name = 'North';
        listSetting.Value__c = 'Alpha';
        insert listSetting;

        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Setup Ignore';
        insert record;

        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual(null, record.SetupInvoiceName__c, 'in-memory setup ignores an ordinary custom object');
        Assert.areEqual(null, record.SetupListValue__c, 'in-memory setup ignores a list custom setting');

        CoverageFormula__c found = [SELECT SetupInvoiceName__c, SetupListValue__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(null, found.SetupInvoiceName__c, 'setup ignores a stored ordinary custom object');
        Assert.areEqual(null, found.SetupListValue__c, 'setup ignores a stored list custom setting');
        Invoice__c storedInvoice = [SELECT Name FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual('Stored Invoice', storedInvoice.Name, 'ordinary custom object row is stored');
        Assert.areEqual('Alpha', CoverageListSetting__c.getInstance('North').Value__c, 'list custom setting row is stored');
    }

    @IsTest
    static void apiSystemAndPermissionGlobalsEvaluate() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Api System Permission';
        insert record;

        Datetime origin = Datetime.newInstanceGmt(1900, 1, 1, 0, 0, 0);
        String partnerUrl = 'https://local.moxygen.sharp/services/Soap/u/9.0/' + UserInfo.getOrganizationId();

        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual(origin, record.OriginDateTime__c, 'in-memory origin datetime');
        Assert.areEqual(UserInfo.getSessionId(), record.ApiSessionId__c, 'in-memory session id');
        Assert.areEqual(false, record.PermissionMissing__c, 'in-memory missing custom permission is false');
        Assert.areEqual(false, record.PermissionAssigned__c, 'in-memory unassigned custom permission is false');
        Assert.areEqual(false, FeatureManagement.checkPermission('CoverageAccess'), 'unassigned feature permission is false');

        CoverageFormula__c found = [SELECT OriginDateTime__c, LowerOriginDateTime__c, ApiSessionId__c, LowerApiSessionId__c, ApiPartnerUrl90__c, PermissionMissing__c, PermissionAssigned__c, LowerPermissionAssigned__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(origin, found.OriginDateTime__c, 'system origin datetime');
        Assert.areEqual(origin, found.LowerOriginDateTime__c, 'lowercase system origin datetime');
        Assert.areEqual(1900, found.OriginDateTime__c.yearGmt(), 'origin datetime year');
        Assert.areEqual(1, found.OriginDateTime__c.monthGmt(), 'origin datetime month');
        Assert.areEqual(1, found.OriginDateTime__c.dayGmt(), 'origin datetime day');
        Assert.areEqual(UserInfo.getSessionId(), found.ApiSessionId__c, 'api session id');
        Assert.areEqual('local-session', found.ApiSessionId__c, 'session id matches the local runtime session');
        Assert.areEqual(UserInfo.getSessionId(), found.LowerApiSessionId__c, 'lowercase api session id');
        Assert.areEqual(partnerUrl, found.ApiPartnerUrl90__c, 'partner server url version 9.0');
        Assert.areEqual(false, found.PermissionMissing__c, 'missing custom permission is false');
        Assert.areEqual(false, found.PermissionAssigned__c, 'unassigned custom permission is false');
        Assert.areEqual(origin, found.get('OriginDateTime__c'), 'dynamic origin datetime formula read');
        Assert.areEqual(UserInfo.getSessionId(), found.get('ApiSessionId__c'), 'dynamic session id formula read');
        Assert.areEqual(false, found.get('PermissionAssigned__c'), 'dynamic unassigned permission formula read');

        Test.assignCustomPermission('CoverageAccess');

        CoverageFormula__c assigned = [SELECT PermissionMissing__c, PermissionAssigned__c, LowerPermissionAssigned__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(true, assigned.PermissionAssigned__c, 'assigned custom permission is true');
        Assert.areEqual(true, assigned.LowerPermissionAssigned__c, 'lowercase assigned custom permission is true');
        Assert.areEqual(false, assigned.PermissionMissing__c, 'other custom permissions stay false');
        Assert.areEqual(true, assigned.get('PermissionAssigned__c'), 'dynamic assigned permission formula read');
        Assert.areEqual(true, FeatureManagement.checkPermission('CoverageAccess'), 'assigned feature permission is true');
        Assert.areEqual(false, FeatureManagement.checkPermission('CoverageMissing'), 'other feature permissions stay false');
    }
}
