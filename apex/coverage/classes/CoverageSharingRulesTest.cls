@IsTest
private class CoverageSharingRulesTest {
    static Id grp(String name) { return [SELECT Id FROM Group WHERE DeveloperName = :name AND Type = 'Regular'].Id; }
    static Id role(String name) { return [SELECT Id FROM UserRole WHERE DeveloperName = :name].Id; }

    static User member(String alias, String groupName, String roleName) {
        User u = new User(LastName = alias, Alias = alias, Email = alias + '@example.com', Username = alias + '.rules@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id,
            UserRoleId = roleName == null ? null : role(roleName));
        System.runAs(new User(Id = UserInfo.getUserId())) {
            insert u;
            insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = [SELECT Id FROM PermissionSet WHERE Name = 'Coverage_Rules'].Id);
            if (groupName != null) insert new GroupMember(GroupId = grp(groupName), UserOrGroupId = u.Id);
        }
        return u;
    }

    static CoverageRuled__c make(String name, String region, Decimal size, Id owner) {
        CoverageRuled__c r = new CoverageRuled__c(Name = name, Region__c = region, Size__c = size, OwnerId = owner);
        insert r;
        return r;
    }

    static Integer visible(User u) {
        Integer n;
        System.runAs(u) { n = [SELECT COUNT() FROM CoverageRuled__c WITH USER_MODE]; }
        return n;
    }

    static List<CoverageRuled__Share> rows(Id recordId) {
        return [SELECT UserOrGroupId, AccessLevel FROM CoverageRuled__Share WHERE ParentId = :recordId AND RowCause = 'Rule'];
    }

    @IsTest static void criteriaRuleFollowsRecordValues() {
        User reader = member('rdr', 'Rule_Readers', null);
        User other = member('oth', null, null);
        CoverageRuled__c r = make('a', 'North', 1, UserInfo.getUserId());
        List<CoverageRuled__Share> shares = rows(r.Id);
        Assert.areEqual(1, shares.size());
        Assert.areEqual(grp('Rule_Readers'), shares[0].UserOrGroupId);
        Assert.areEqual('Read', shares[0].AccessLevel);
        Assert.areEqual(1, visible(reader));
        Assert.areEqual(0, visible(other));
        UserRecordAccess access = [SELECT RecordId, HasReadAccess, HasEditAccess FROM UserRecordAccess WHERE UserId = :reader.Id AND RecordId = :r.Id];
        Assert.isTrue(access.HasReadAccess);
        Assert.isFalse(access.HasEditAccess);

        r.Region__c = 'South';
        update r;
        Assert.areEqual(0, rows(r.Id).size());
        Assert.areEqual(0, visible(reader));
    }

    @IsTest static void booleanFilterSharesWithAllInternalUsers() {
        User u = member('any', null, null);
        CoverageRuled__c big = make('a', 'South', 150, UserInfo.getUserId());
        make('Open door', 'South', 1, UserInfo.getUserId());
        make('closed', 'South', 1, UserInfo.getUserId());
        Assert.areEqual(2, visible(u));
        Assert.areEqual('Edit', rows(big.Id)[0].AccessLevel);
        System.runAs(u) { Database.update(new CoverageRuled__c(Id = big.Id, Name = 'b'), AccessLevel.USER_MODE); }
    }

    @IsTest static void ownerRulesMatchRolesAndGroups() {
        User reader = member('rdr', 'Rule_Readers', null);
        User rep = member('rep', null, 'Rule_Rep');
        User owner = member('own', 'Rule_Owners', null);
        CoverageRuled__c fromRep = make('a', null, 1, rep.Id);
        Assert.areEqual(1, visible(reader));
        Assert.areEqual('Edit', rows(fromRep.Id)[0].AccessLevel);

        CoverageRuled__c fromGroup = make('b', null, 1, owner.Id);
        Assert.areEqual(2, visible(rep));
        Group target = [SELECT Type, RelatedId FROM Group WHERE Id = :rows(fromGroup.Id)[0].UserOrGroupId];
        Assert.areEqual('RoleAndSubordinates', target.Type);
        Assert.areEqual(role('Rule_Boss'), target.RelatedId);

        fromRep.OwnerId = UserInfo.getUserId();
        update fromRep;
        Assert.areEqual(0, visible(reader));
    }

    @IsTest static void managersInheritMemberAccess() {
        User rep = member('rep', 'Rule_Readers', 'Rule_Rep');
        User boss = member('boss', null, 'Rule_Boss');
        make('a', 'West', 1, UserInfo.getUserId());
        Assert.areEqual(1, visible(boss));
    }

    static void clearLog() { CoverageChangeLog.headers.clear(); CoverageChangeLog.values.clear(); }

    @IsTest static void changeEventsNeedOptIn() {
        clearLog();
        insert new Account(Name = 'Quiet');
        Test.getEventBus().deliver();
        Assert.areEqual(0, CoverageChangeLog.headers.size());
    }

    @IsTest static void changeEventsDescribeDml() {
        clearLog();
        Test.enableChangeDataCapture();
        Account a = new Account(Name = 'Loud', Industry = 'Energy', Website = 'example.com');
        insert a;
        Assert.areEqual(0, CoverageChangeLog.headers.size());
        Test.getEventBus().deliver();
        EventBus.ChangeEventHeader created = CoverageChangeLog.headers[0];
        Assert.areEqual('CREATE', created.changeType);
        Assert.areEqual('Account', created.entityName);
        Assert.areEqual(a.Id, created.getRecordIds()[0]);
        Assert.areEqual(UserInfo.getUserId(), created.commitUser);
        Assert.areEqual('Energy', CoverageChangeLog.values[0]);

        update new Account(Id = a.Id, Industry = 'Retail', Website = null);
        delete a;
        undelete a;
        Test.getEventBus().deliver();
        Assert.areEqual(4, CoverageChangeLog.headers.size());
        EventBus.ChangeEventHeader changed = CoverageChangeLog.headers[1];
        Assert.areEqual('UPDATE', changed.changeType);
        Assert.isTrue(changed.changedFields.contains('Industry'));
        Assert.isFalse(changed.changedFields.contains('Name'));
        Assert.isTrue(changed.nulledFields.contains('Website'));
        Assert.areEqual('Retail', CoverageChangeLog.values[1]);
        Assert.areEqual('DELETE', CoverageChangeLog.headers[2].changeType);
        Assert.areEqual('UNDELETE', CoverageChangeLog.headers[3].changeType);
    }

    @IsTest static void customChangeEventsAndRollback() {
        clearLog();
        Test.enableChangeDataCapture();
        Savepoint sp = Database.setSavepoint();
        make('gone', 'East', 1, UserInfo.getUserId());
        Database.rollback(sp);
        Test.startTest();
        make('kept', 'West', 1, UserInfo.getUserId());
        Test.stopTest();
        Assert.areEqual(1, CoverageChangeLog.headers.size());
        Assert.areEqual('CoverageRuled__c', CoverageChangeLog.headers[0].entityName);
        Assert.areEqual('West', CoverageChangeLog.values[0]);
    }
}
