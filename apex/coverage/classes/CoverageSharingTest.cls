@IsTest
private class CoverageSharingTest {
    static User member(String alias) {
        User u = new User(LastName = alias, Alias = alias, Email = alias + '@example.com', Username = alias + '.share@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = 'Standard User'].Id);
        System.runAs(new User(Id = UserInfo.getUserId())) {
            insert u;
            insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = [SELECT Id FROM PermissionSet WHERE Name = 'Coverage_Sharing'].Id);
        }
        return u;
    }

    static UserRecordAccess access(Id userId, Id recordId) {
        return [SELECT RecordId, HasReadAccess, HasEditAccess, HasDeleteAccess, HasTransferAccess, HasAllAccess, MaxAccessLevel
            FROM UserRecordAccess WHERE UserId = :userId AND RecordId = :recordId];
    }

    static CoverageSecret__c secret(Id owner) {
        CoverageSecret__c s = new CoverageSecret__c(Name = 's', OwnerId = owner);
        insert s;
        return s;
    }

    @IsTest static void adminIsUnaffected() {
        User u = member('one');
        CoverageSecret__c s = secret(u.Id);
        Assert.areEqual(1, CoverageSharing.count());
        CoverageSharing.save(new CoverageSecret__c(Id = s.Id, Name = 'x'));
        Assert.areEqual('All', access(UserInfo.getUserId(), s.Id).MaxAccessLevel);
        Assert.areEqual('Private', [SELECT InternalSharingModel FROM EntityDefinition WHERE QualifiedApiName = 'CoverageSecret__c'].InternalSharingModel);
    }

    @IsTest static void classModes() {
        User u = member('one');
        secret(UserInfo.getUserId());
        CoverageSharing.Open open = new CoverageSharing.Open();
        System.runAs(u) {
            Assert.areEqual(0, CoverageSharing.count());
            Assert.areEqual(0, CoverageSharing.viaInherits());
            Assert.areEqual(0, new CoverageSharing.Inherits().count());
            Assert.areEqual(1, CoverageSharing.viaOpen());
            Assert.areEqual(1, open.viaInherits());
            Assert.areEqual(0, open.viaShared());
            Assert.areEqual(0, open.userMode());
            Assert.areEqual(0, open.userModeList());
            Assert.areEqual(0, open.userModeDynamic());
            Assert.areEqual(0, open.userModeAggregate());
            Assert.isFalse(open.userModeLocator());
            Assert.areEqual(0, Database.getCursor('SELECT Id FROM CoverageSecret__c', AccessLevel.USER_MODE).getNumRecords());
        }
    }

    @IsTest static void ownershipAndDml() {
        User u = member('one');
        CoverageSecret__c other = secret(UserInfo.getUserId());
        CoverageSecret__c mine = secret(u.Id);
        UserRecordAccess hidden = access(u.Id, other.Id);
        Assert.isFalse(hidden.HasReadAccess);
        Assert.areEqual('None', hidden.MaxAccessLevel);
        UserRecordAccess owned = access(u.Id, mine.Id);
        Assert.isTrue(owned.HasAllAccess && owned.HasTransferAccess && owned.HasDeleteAccess);
        Assert.areEqual('All', owned.MaxAccessLevel);
        System.runAs(u) {
            Assert.areEqual(1, CoverageSharing.count());
            CoverageSharing.save(new CoverageSecret__c(Id = mine.Id, Name = 'x'));
            try {
                CoverageSharing.save(new CoverageSecret__c(Id = other.Id, Name = 'x'));
                Assert.fail('update');
            } catch (DmlException e) {
                Assert.areEqual(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, e.getDmlType(0));
            }
            try {
                CoverageSharing.remove(other);
                Assert.fail('delete');
            } catch (DmlException e) {
                Assert.areEqual(StatusCode.INSUFFICIENT_ACCESS_OR_READONLY, e.getDmlType(0));
            }
            List<Database.SaveResult> results = Database.update(new List<CoverageSecret__c>{
                new CoverageSecret__c(Id = other.Id, Name = 'y'), new CoverageSecret__c(Id = mine.Id, Name = 'y') }, false);
            Assert.isFalse(results[0].isSuccess());
            Assert.isTrue(results[1].isSuccess());
            CoverageSharing.Open open = new CoverageSharing.Open();
            open.save(new CoverageSecret__c(Id = other.Id, Name = 'z'));
            Boolean denied = false;
            try { open.saveAsUser(new CoverageSecret__c(Id = other.Id, Name = 'w')); } catch (DmlException e) { denied = true; }
            Assert.isTrue(denied);
            Assert.isFalse(Database.delete(other, false, AccessLevel.USER_MODE).isSuccess());
        }
    }

    @IsTest static void manualShares() {
        User u = member('one');
        CoverageSecret__c s = secret(UserInfo.getUserId());
        CoverageSecret__Share share = new CoverageSecret__Share(ParentId = s.Id, UserOrGroupId = u.Id, AccessLevel = 'Read');
        insert share;
        Assert.areEqual('Manual', [SELECT RowCause FROM CoverageSecret__Share WHERE Id = :share.Id].RowCause);
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageSecret__Share WHERE ParentId = :s.Id AND RowCause = 'Owner']);
        Assert.areEqual('Read', access(u.Id, s.Id).MaxAccessLevel);
        System.runAs(u) { Assert.areEqual(1, CoverageSharing.count()); }
        share.AccessLevel = 'Edit';
        update share;
        Assert.areEqual('Edit', access(u.Id, s.Id).MaxAccessLevel);
        System.runAs(u) { CoverageSharing.save(new CoverageSecret__c(Id = s.Id, Name = 'x')); }
        User second = member('two');
        update new CoverageSecret__c(Id = s.Id, OwnerId = second.Id);
        Assert.areEqual('None', access(u.Id, s.Id).MaxAccessLevel);

        Group g = new Group(Name = 'Readers');
        System.runAs(new User(Id = UserInfo.getUserId())) {
            insert g;
            insert new GroupMember(GroupId = g.Id, UserOrGroupId = u.Id);
        }
        insert new CoverageSecret__Share(ParentId = s.Id, UserOrGroupId = g.Id, AccessLevel = 'Read', RowCause = 'Manual');
        Assert.areEqual('Read', access(u.Id, s.Id).MaxAccessLevel);
    }

    @IsTest static void readOnlyAndChildModels() {
        User u = member('one');
        CoverageNotice__c n = new CoverageNotice__c(Name = 'n');
        insert n;
        Assert.areEqual('Read', access(u.Id, n.Id).MaxAccessLevel);
        CoverageSecret__c hidden = secret(UserInfo.getUserId());
        CoverageSecret__c mine = secret(u.Id);
        CoverageSecretLine__c a = new CoverageSecretLine__c(Name = 'a', Secret__c = hidden.Id);
        CoverageSecretLine__c b = new CoverageSecretLine__c(Name = 'b', Secret__c = mine.Id);
        insert new List<CoverageSecretLine__c>{ a, b };
        Assert.areEqual('None', access(u.Id, a.Id).MaxAccessLevel);
        Assert.areEqual('Delete', access(u.Id, b.Id).MaxAccessLevel);
        Account acct = new Account(Name = 'A');
        insert acct;
        Assert.areEqual('Edit', access(u.Id, acct.Id).MaxAccessLevel);
        System.runAs(u) {
            Assert.areEqual(1, Database.countQuery('SELECT COUNT() FROM CoverageNotice__c', AccessLevel.USER_MODE));
            List<CoverageSecretLine__c> lines = Database.query('SELECT Id FROM CoverageSecretLine__c', AccessLevel.USER_MODE);
            Assert.areEqual(1, lines.size());
            Assert.areEqual(b.Id, lines[0].Id);
        }
    }

    @IsTest static void activities() {
        User u = new User(LastName = 'act', Alias = 'act', Email = 'act@example.com', Username = 'act.share@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            Profile = new Profile(Name = 'Minimum Access - Salesforce'));
        insert new Task(Subject = 'theirs');
        System.runAs(u) {
            insert new Task(Subject = 'mine');
            Assert.areEqual(1, Database.countQuery('SELECT COUNT() FROM Task', AccessLevel.USER_MODE));
        }
    }
}
