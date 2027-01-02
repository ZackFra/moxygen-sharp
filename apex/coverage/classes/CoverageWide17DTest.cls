@IsTest
private class CoverageWide17DTest {
    static User draft(String tag, String profile) {
        return new User(LastName = 'W17' + tag, Alias = 'w17' + tag, Email = 'w17' + tag + '@example.com', Username = 'w17d' + tag + '@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = :profile].Id);
    }

    static User makeUser(String tag, String profile) {
        User u = draft(tag, profile);
        insert u;
        return u;
    }

    static PermissionSet permSet(String name) {
        PermissionSet p = new PermissionSet(Name = name, Label = name);
        insert p;
        return p;
    }

    static void grant(User u, PermissionSet p) {
        p.Name = 'W17grant';
        p.Label = 'W17grant';
        insert p;
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = p.Id);
    }

    static String crud(SObjectType t) {
        DescribeSObjectResult d = t.getDescribe();
        return (d.isAccessible() ? 'R' : '-') + (d.isCreateable() ? 'C' : '-') + (d.isUpdateable() ? 'U' : '-') + (d.isDeletable() ? 'D' : '-');
    }

    static String outcome(Database.SaveResult s) {
        return s.isSuccess() ? 'ok' : String.valueOf(s.getErrors()[0].getStatusCode());
    }

    static String outcome(Database.DeleteResult s) {
        return s.isSuccess() ? 'ok' : String.valueOf(s.getErrors()[0].getStatusCode());
    }

    @IsTest
    static void userDescribeUnderEveryProfile() {
        Integer i = 0;
        for (String profile : new List<String>{ 'Standard User', 'Read Only', 'Contract Manager', 'Solution Manager', 'Marketing User', 'Minimum Access - Salesforce' }) {
            User u = makeUser(String.valueOf(i++), profile);
            System.runAs(u) {
                Assert.areEqual('RCU-', crud(User.SObjectType), profile);
                Assert.areEqual('RC-D', crud(GroupMember.SObjectType), profile);
                Assert.isTrue(User.IsActive.getDescribe().isUpdateable(), profile);
                Assert.isFalse(User.ProfileId.getDescribe().isUpdateable(), profile);
                Assert.isFalse(User.ManagerId.getDescribe().isUpdateable(), profile);
                Assert.areEqual(profile != 'Minimum Access - Salesforce', User.UserRoleId.getDescribe().isUpdateable(), profile);
            }
        }
    }

    @IsTest
    static void managerProfilesUseSalesforceLicense() {
        Assert.areEqual('Salesforce', [SELECT UserLicense.Name FROM Profile WHERE Name = 'Contract Manager'].UserLicense.Name);
        Assert.areEqual('Salesforce', [SELECT UserLicense.Name FROM Profile WHERE Name = 'Solution Manager'].UserLicense.Name);
        Assert.areEqual('Salesforce Platform', [SELECT UserLicense.Name FROM Profile WHERE Name = 'Standard Platform User'].UserLicense.Name);
    }

    @IsTest
    static void nonAdminCannotChangeOtherUsers() {
        User u = makeUser('a', 'Standard User');
        User other = makeUser('b', 'Standard User');
        User fresh = draft('c', 'Standard User');
        System.runAs(u) {
            for (AccessLevel level : new List<AccessLevel>{ AccessLevel.USER_MODE, AccessLevel.SYSTEM_MODE }) {
                Database.SaveResult s = Database.update(new User(Id = other.Id, IsActive = false), false, level);
                Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(s));
                Assert.areEqual('insufficient access rights on cross-reference id: ' + String.valueOf(other.Id).left(15), s.getErrors()[0].getMessage());
                Assert.isNull(s.getId());
                Assert.areEqual('ok', outcome(Database.update(new User(Id = u.Id, Title = 'Clerk'), false, level)));
            }
            Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', outcome(Database.insert(fresh, false, AccessLevel.USER_MODE)));
            Assert.areEqual('REQUIRED_FIELD_MISSING', outcome(Database.insert(fresh, false, AccessLevel.SYSTEM_MODE)));
            Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', outcome(Database.update(new User(Id = u.Id, ManagerId = other.Id), false, AccessLevel.USER_MODE)));
            Assert.areEqual('ok', outcome(Database.update(new User(Id = u.Id, ManagerId = other.Id), false, AccessLevel.SYSTEM_MODE)));
            Assert.areEqual('INVALID_FIELD_FOR_INSERT_UPDATE', outcome(Database.update(new User(Id = u.Id, UserPermissionsMarketingUser = true), false, AccessLevel.SYSTEM_MODE)));
            try {
                update as user new User(Id = other.Id, LastName = 'x');
                Assert.fail('expected a failure');
            } catch (DmlException e) {
                Assert.isTrue(e.getMessage().contains('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY'), e.getMessage());
            }
        }
    }

    @IsTest
    static void selfDeactivationFails() {
        User u = makeUser('a', 'Standard User');
        String message = 'To self-deactivate, the org must enable the user self-deactivation setting and the usertype must be external.';
        Database.SaveResult admin = Database.update(new User(Id = UserInfo.getUserId(), IsActive = false), false);
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', outcome(admin));
        Assert.areEqual(message, admin.getErrors()[0].getMessage());
        System.runAs(u) {
            Database.SaveResult s = Database.update(new User(Id = u.Id, IsActive = false), false, AccessLevel.USER_MODE);
            Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', outcome(s));
            Assert.areEqual(message, s.getErrors()[0].getMessage());
        }
    }

    @IsTest
    static void setupDmlByNonAdmin() {
        User u = makeUser('a', 'Standard User');
        PermissionSet p = permSet('W17p');
        Group g = new Group(Name = 'W17g');
        insert g;
        UserRole role = new UserRole(Name = 'W17r');
        insert role;
        System.runAs(u) {
            PermissionSetAssignment a = new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = p.Id);
            Assert.areEqual('DML operation INSERT not allowed on PermissionSetAssignment', Database.insert(a, false, AccessLevel.USER_MODE).getErrors()[0].getMessage());
            Assert.areEqual('ok', outcome(Database.insert(a, false, AccessLevel.SYSTEM_MODE)));
            Assert.areEqual('DELETE_FAILED', outcome(Database.delete(a, false, AccessLevel.USER_MODE)));
            Assert.areEqual('DELETE_FAILED', outcome(Database.delete(role, false, AccessLevel.USER_MODE)));
            Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', outcome(Database.update(new PermissionSet(Id = p.Id, Label = 'x'), false, AccessLevel.USER_MODE)));
            ObjectPermissions op = new ObjectPermissions(ParentId = p.Id, SobjectType = 'Account', PermissionsRead = true);
            Assert.areEqual('CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY', outcome(Database.insert(op, false, AccessLevel.USER_MODE)));
            Assert.areEqual('ok', outcome(Database.insert(op, false, AccessLevel.SYSTEM_MODE)));
            for (AccessLevel level : new List<AccessLevel>{ AccessLevel.USER_MODE, AccessLevel.SYSTEM_MODE }) {
                Database.SaveResult s = Database.insert(new GroupMember(GroupId = g.Id, UserOrGroupId = u.Id), false, level);
                Assert.areEqual('insufficient access rights on cross-reference id', s.getErrors()[0].getMessage());
                Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(Database.delete(g, false, level)));
            }
        }
    }

    @IsTest
    static void assignPermissionSetsGrant() {
        User u = makeUser('a', 'Standard User');
        User other = makeUser('b', 'Standard User');
        PermissionSet p = permSet('W17p');
        grant(u, new PermissionSet(PermissionsAssignPermissionSets = true));
        System.runAs(u) {
            Assert.areEqual('RCUD', crud(PermissionSetAssignment.SObjectType));
            Assert.areEqual('R---', crud(PermissionSet.SObjectType));
            Assert.areEqual('ok', outcome(Database.insert(new PermissionSetAssignment(AssigneeId = other.Id, PermissionSetId = p.Id), false, AccessLevel.USER_MODE)));
            Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(Database.update(new User(Id = other.Id, Title = 'x'), false, AccessLevel.USER_MODE)));
        }
    }

    @IsTest
    static void manageUsersGrant() {
        User u = makeUser('a', 'Standard User');
        User other = makeUser('b', 'Standard User');
        User fresh = draft('c', 'Standard User');
        PermissionSet manager = new PermissionSet(PermissionsManageUsers = true);
        for (String needed : 'AssignPermissionSets DelegatedTwoFactor FreezeUsers ManageInternalUsers ManageIpAddresses ManageLoginAccessPolicies ManagePasswordPolicies ManageProfilesPermissionsets ManageRoles ManageSharing MonitorLoginHistory ResetPasswords ViewAllUsers ViewRoles ViewSetup'.split(' ')) manager.put('Permissions' + needed, true);
        grant(u, manager);
        System.runAs(u) {
            Assert.areEqual('RCUD', crud(PermissionSetAssignment.SObjectType));
            Assert.areEqual('RCUD', crud(PermissionSet.SObjectType));
            Assert.areEqual('RCUD', crud(UserRole.SObjectType));
            Assert.areEqual('R---', crud(ObjectPermissions.SObjectType));
            Assert.isTrue(User.ProfileId.getDescribe().isUpdateable());
            Assert.areEqual('ok', outcome(Database.insert(fresh, false, AccessLevel.USER_MODE)));
            Assert.areEqual('ok', outcome(Database.update(new User(Id = other.Id, IsActive = false), false, AccessLevel.USER_MODE)));
            Assert.areEqual('ok', outcome(Database.insert(new UserRole(Name = 'W17r'), false, AccessLevel.USER_MODE)));
            Group g = new Group(Name = 'W17g');
            Assert.areEqual('ok', outcome(Database.insert(g, false, AccessLevel.USER_MODE)));
            Assert.areEqual('ok', outcome(Database.insert(new GroupMember(GroupId = g.Id, UserOrGroupId = u.Id), false, AccessLevel.USER_MODE)));
        }
    }
}
