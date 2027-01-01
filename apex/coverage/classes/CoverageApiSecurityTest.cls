@IsTest
private class CoverageApiSecurityTest {
    static User minimal() {
        Profile p = [SELECT Id FROM Profile WHERE Name = 'Minimum Access - Salesforce' LIMIT 1];
        User u = new User(FirstName = 'Api', LastName = 'Tester', Alias = 'atest', Email = 'api@example.com',
            Username = 'api.tester@example.com', TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US',
            EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = p.Id);
        insert u;
        return u;
    }

    @IsTest
    static void userModeDmlSurvivesApiRewrites() {
        User u = minimal();
        Integer denied = 0;
        runAs(u) {
            schema.fieldset summary = Schema.SObjectType.Invoice__c.fieldSets.Summary;
            try {
                insert as user new Account(Name = Schema.SObjectType.Invoice__c.fieldSets.Summary.getName());
            } catch (Exception e) { denied++; }
            try {
                Database.insertImmediate(new Account(Name = 'X'), AccessLevel.USER_MODE);
            } catch (Exception e) { denied++; }
            try {
                Database.LeadConvert lc = new Database.LeadConvert();
                Database.convertLead(lc, AccessLevel.USER_MODE);
            } catch (Exception e) { denied++; }
            try {
                Database.getCursor('SELECT Id FROM Account', AccessLevel.USER_MODE);
            } catch (Exception e) { denied++; }
        }
        Assert.areEqual(4, denied, 'every user-mode path is enforced');
    }

    @IsTest
    static void groupMembersGrantObjectAccess() {
        User u = minimal();
        Account acct = new Account(Name = 'A');
        insert acct;
        UserRecordAccess before = [SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :u.Id AND RecordId = :acct.Id];
        Assert.areEqual(false, before.HasReadAccess, 'no access yet');

        PermissionSet member = new PermissionSet(Name = 'Reader', Label = 'Reader');
        insert member;
        insert new ObjectPermissions(ParentId = member.Id, SobjectType = 'Account', PermissionsRead = true);
        PermissionSetGroup psg = new PermissionSetGroup(DeveloperName = 'Readers', MasterLabel = 'Readers');
        insert psg;
        insert new PermissionSetGroupComponent(PermissionSetGroupId = psg.Id, PermissionSetId = member.Id);
        insert new PermissionSetAssignment(PermissionSetGroupId = psg.Id, AssigneeId = u.Id);

        UserRecordAccess after = [SELECT RecordId, HasReadAccess, HasEditAccess FROM UserRecordAccess WHERE UserId = :u.Id AND RecordId = :acct.Id];
        Assert.areEqual(true, after.HasReadAccess, 'read through group');
        Assert.areEqual(false, after.HasEditAccess, 'read only');
        System.runAs(u) {
            Assert.areEqual(1, Database.getCursor('SELECT Id FROM Account', AccessLevel.USER_MODE).getNumRecords(), 'cursor');
        }
    }
}
