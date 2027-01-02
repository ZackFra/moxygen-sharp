@IsTest
private class CoverageUserRoleTest {
    @IsTest
    static void currentUserRoleIsSeededAndQueryable() {
        Id roleId = UserInfo.getUserRoleId();
        Assert.isNotNull(roleId, 'current user role id');

        UserRole role = [SELECT Id, Name, DeveloperName FROM UserRole WHERE Id = :roleId LIMIT 1];
        Assert.areEqual(roleId, role.Id, 'seeded role id');
        Assert.areEqual('CEO', role.Name, 'seeded role name');
        Assert.areEqual('CEO', role.DeveloperName, 'seeded role developer name');
        Assert.areEqual('Name', UserRole.Name.getDescribe().getName(), 'role name token');
        Assert.areEqual('DeveloperName', UserRole.DeveloperName.getDescribe().getName(), 'role developer token');

        Id userId = UserInfo.getUserId();
        User current = [SELECT Id, FirstName, LastName, Name, Username, Email, ProfileId, UserRoleId, IsActive FROM User WHERE Id = :userId LIMIT 1];
        Assert.areEqual(userId, current.Id, 'current user id');
        Assert.areEqual(UserInfo.getFirstName(), current.FirstName, 'current user first name');
        Assert.areEqual(UserInfo.getLastName(), current.LastName, 'current user last name');
        Assert.areEqual(UserInfo.getName(), current.Name, 'current user name');
        Assert.areEqual(UserInfo.getUserName(), current.Username, 'current user username');
        Assert.areEqual(UserInfo.getUserEmail(), current.Email, 'current user email');
        Assert.areEqual(UserInfo.getProfileId(), current.ProfileId, 'current user profile');
        Assert.areEqual(roleId, current.UserRoleId, 'current user role assignment');
        Assert.areEqual(true, current.IsActive, 'current user is active');
        Assert.areEqual('UserRoleId', User.UserRoleId.getDescribe().getName(), 'user role token');
    }

    @IsTest
    static void userRoleFormulaGlobalsEvaluate() {
        CoverageFormula__c record = new CoverageFormula__c();
        record.Name = 'Role Globals';
        insert record;

        Id roleId = UserInfo.getUserRoleId();
        UserRole role = [SELECT Id, Name FROM UserRole WHERE Id = :roleId LIMIT 1];
        Formula.recalculateFormulas(new List<SObject>{ record });
        Assert.areEqual(role.Name, record.UserRoleName__c, 'in-memory user role name');
        Assert.areEqual(roleId.to15(), record.UserRoleId__c, 'in-memory user role id');

        CoverageFormula__c found = [SELECT UserRoleName__c, UserRoleId__c FROM CoverageFormula__c WHERE Id = :record.Id];
        Assert.areEqual(role.Name, found.UserRoleName__c, 'user role name');
        Assert.areEqual(roleId.to15(), found.UserRoleId__c, 'user role id');
        Assert.areEqual(role.Name, found.get('UserRoleName__c'), 'dynamic user role name');
        Assert.areEqual(roleId.to15(), found.get('UserRoleId__c'), 'dynamic user role id');
    }
}
