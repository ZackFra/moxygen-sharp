@IsTest
private class CoverageWide19DTest {
    static final String MINIMUM = 'Minimum Access - Salesforce';

    static User makeUser(String tag, String profile) {
        User u = new User(LastName = 'W19' + tag, Alias = 'w19' + tag, Email = 'w19' + tag + '@example.com', Username = 'w19d' + tag + '@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = :profile].Id);
        System.runAs(new User(Id = UserInfo.getUserId())) { insert u; }
        return u;
    }

    static void grant(User u, List<String> objects, List<String> fields) {
        System.runAs(new User(Id = UserInfo.getUserId())) {
            PermissionSet p = new PermissionSet(Name = 'W19grant', Label = 'W19grant');
            insert p;
            for (String o : objects)
                insert new ObjectPermissions(ParentId = p.Id, SobjectType = o, PermissionsRead = true, PermissionsCreate = true, PermissionsEdit = true, PermissionsDelete = true);
            for (String f : fields)
                insert new FieldPermissions(ParentId = p.Id, SobjectType = f.substringBefore('.'), Field = f, PermissionsRead = true, PermissionsEdit = true);
            insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = p.Id);
        }
    }

    static String outcome(Database.SaveResult s) {
        return s.isSuccess() ? 'ok' : String.valueOf(s.getErrors()[0].getStatusCode());
    }

    static String access(Id userId, Id recordId) {
        List<UserRecordAccess> rows = [SELECT RecordId, MaxAccessLevel, HasReadAccess, HasEditAccess, HasDeleteAccess, HasTransferAccess, HasAllAccess
            FROM UserRecordAccess WHERE UserId = :userId AND RecordId = :recordId];
        if (rows.isEmpty()) return 'none';
        UserRecordAccess a = rows[0];
        return a.MaxAccessLevel + (a.HasReadAccess ? 'r' : '-') + (a.HasEditAccess ? 'e' : '-') + (a.HasDeleteAccess ? 'd' : '-') + (a.HasTransferAccess ? 't' : '-') + (a.HasAllAccess ? 'a' : '-');
    }

    static String failure(String soql) {
        try { Database.query(soql); return 'ok'; } catch (QueryException e) { return e.getMessage(); }
    }

    static WorkOrderShare share(Id parent, Id who, String level) {
        return new WorkOrderShare(ParentId = parent, UserOrGroupId = who, AccessLevel = level);
    }

    @IsTest
    static void permissionDependencies() {
        Database.SaveResult s = Database.insert(new PermissionSet(Name = 'W19a', Label = 'W19a', PermissionsViewSetup = true), false);
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', outcome(s));
        Assert.areEqual('Permission ViewSetup depends on permission(s): ViewRoles', s.getErrors()[0].getMessage());
        s = Database.insert(new PermissionSet(Name = 'W19a', Label = 'W19a', PermissionsCustomizeApplication = true, PermissionsViewSetup = true), false);
        Assert.areEqual('Permission ViewSetup depends on permission(s): ViewRoles', s.getErrors()[0].getMessage());
        s = Database.insert(new PermissionSet(Name = 'W19a', Label = 'W19a', PermissionsModifyAllData = true), false);
        Assert.isTrue(s.getErrors()[0].getMessage().startsWith('Permission ModifyAllData depends on permission(s): AssignTopics, '));
        PermissionSet p = new PermissionSet(Name = 'W19a', Label = 'W19a', PermissionsViewSetup = true, PermissionsViewRoles = true);
        insert p;
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', outcome(Database.update(new PermissionSet(Id = p.Id, PermissionsViewRoles = false), false)));
        Assert.areEqual('ok', outcome(Database.update(new PermissionSet(Id = p.Id, PermissionsModifyMetadata = true), false)));
        s = Database.update(new PermissionSet(Id = p.Id, PermissionsCustomizeApplication = true), false);
        Assert.areEqual('Permission CustomizeApplication depends on permission(s): ManageCustomPermissions, ManageTranslation', s.getErrors()[0].getMessage());
    }

    @IsTest
    static void modifyAllDataIsNotAdministration() {
        User u = makeUser('a', MINIMUM);
        User other = makeUser('b', 'Standard User');
        System.runAs(new User(Id = UserInfo.getUserId())) {
            insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = [SELECT Id FROM PermissionSet WHERE Name = 'Wide19D_AllData'].Id);
        }
        WorkOrder w = new WorkOrder(Subject = 'w');
        insert w;
        Assert.areEqual('Allredta', access(u.Id, w.Id));
        Assert.areEqual('Readr----', access(u.Id, other.Id));
        System.runAs(u) {
            Assert.isTrue(Schema.SObjectType.WorkOrder.isDeletable());
            Assert.isFalse(Schema.SObjectType.Campaign.isDeletable());
            Assert.isFalse(Account.Phone.getDescribe().isAccessible());
            Assert.isFalse(Schema.SObjectType.PermissionSet.isCreateable());
            Assert.isTrue(Schema.SObjectType.Profile.isAccessible());
            Assert.areEqual(1, [SELECT COUNT() FROM WorkOrder WHERE Id = :w.Id]);
            Assert.isTrue(failure('SELECT Phone FROM Account WITH USER_MODE').startsWith('No such column \'Phone\''));
            Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(Database.update(new User(Id = other.Id, Title = 'x'), false, AccessLevel.SYSTEM_MODE)));
        }
    }

    @IsTest
    static void licenseFlagsAndBareProfiles() {
        Assert.isTrue(Schema.SObjectType.User.fields.getMap().containsKey('UserPermissionsSupportUser'));
        User u = makeUser('a', 'Standard User');
        User read = [SELECT UserPermissionsSupportUser, UserPermissionsCallCenterAutoLogin FROM User WHERE Id = :u.Id];
        Assert.isFalse(read.UserPermissionsSupportUser);
        Assert.isFalse(read.UserPermissionsCallCenterAutoLogin);
        User bare = makeUser('b', 'Cov.Profile');
        System.runAs(bare) {
            Assert.isTrue(Schema.SObjectType.User.isUpdateable());
            Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(Database.update(new User(Id = u.Id, Title = 'x'), false, AccessLevel.SYSTEM_MODE)));
        }
    }

    @IsTest
    static void stripRelationships() {
        User u = makeUser('a', MINIMUM);
        grant(u, new List<String>{ 'Account' }, new List<String>{ 'Account.Phone' });
        Account a = new Account(Name = 'A', Phone = '1');
        insert a;
        insert new Contact(LastName = 'C', AccountId = a.Id);
        List<Account> rows = [SELECT Name, (SELECT LastName FROM Contacts) FROM Account];
        List<Account> none = [SELECT Name, (SELECT LastName FROM Contacts WHERE LastName = 'zz') FROM Account];
        List<Account> owned = [SELECT Name, Fax, Owner.Name FROM Account];
        System.runAs(u) {
            SObjectAccessDecision d = Security.stripInaccessible(AccessType.READABLE, rows);
            Account safe = (Account) d.getRecords()[0];
            Assert.areEqual(0, safe.Contacts.size());
            Assert.isTrue(d.getRemovedFields().isEmpty() || !d.getRemovedFields().get('Account').contains('Contacts'));
            try { String x = safe.Website; Assert.fail('unqueried'); } catch (SObjectException e) { Assert.isTrue(e.getMessage().contains('Account.Website')); }
            Assert.isTrue(Security.stripInaccessible(AccessType.READABLE, none).getRemovedFields().get('Account').contains('Contacts'));
            d = Security.stripInaccessible(AccessType.UPDATABLE, owned);
            Assert.isTrue(d.getRemovedFields().get('Account').contains('Fax'));
            Assert.isTrue(d.getRemovedFields().get('User').contains('Name'));
            try {
                Security.stripInaccessible(AccessType.READABLE, new List<SObject>{ new Account(Name = 'x'), new Lead(LastName = 'y') });
                Assert.fail('mixed');
            } catch (NoAccessException e) { Assert.areEqual('No access to entity', e.getMessage()); }
        }
    }

    @IsTest
    static void stripParents() {
        User u = makeUser('a', MINIMUM);
        grant(u, new List<String>{ 'Contact' }, new List<String>{ 'Contact.AccountId' });
        Account a = new Account(Name = 'A');
        insert a;
        insert new Contact(LastName = 'C', AccountId = a.Id);
        List<Contact> rows = [SELECT LastName, Name, Account.Name FROM Contact];
        System.runAs(u) {
            Assert.isFalse(Contact.AccountId.getDescribe().isAccessible());
            SObjectAccessDecision d = Security.stripInaccessible(AccessType.READABLE, rows);
            Contact safe = (Contact) d.getRecords()[0];
            Assert.areEqual(a.Id, safe.Account.Id);
            Assert.isTrue(d.getRemovedFields().get('Account').contains('Name'));
            Assert.isTrue(d.getRemovedFields().get('Contact').contains('AccountId'));
            Assert.isTrue(Security.stripInaccessible(AccessType.UPDATABLE, rows).getRemovedFields().get('Contact').contains('Name'));
            Assert.isTrue(failure('SELECT Account.Name FROM Contact WITH USER_MODE').startsWith('Didn\'t understand relationship \'Account\' in field path.'));
            Assert.isTrue(failure('SELECT AccountId FROM Contact WITH USER_MODE').startsWith('No such column \'AccountId\''));
        }
    }

    @IsTest
    static void securedQueries() {
        User u = makeUser('a', MINIMUM);
        grant(u, new List<String>{ 'Account' }, new List<String>{ 'Account.Phone' });
        System.runAs(u) {
            Assert.areEqual('Invalid field: \'Website\'', failure('SELECT MAX(Website) FROM Account WITH USER_MODE'));
            Assert.isTrue(failure('SELECT Id FROM Account WHERE Website = null WITH USER_MODE ORDER BY Fax').startsWith('No such column \'Fax\''));
            Assert.isTrue(failure('SELECT Parent.Website FROM Account WITH USER_MODE').startsWith('No such relation \'Parent\' on entity \'Account\'.'));
            Assert.isTrue(failure('SELECT Owner.ProfileId FROM Account WITH USER_MODE').startsWith('No such column \'ProfileId\' on entity \'User\'.'));
            Assert.isTrue(failure('SELECT WhatId FROM Task WITH USER_MODE').startsWith('No such column \'WhatId\''));
            Assert.areEqual('Insufficient permissions: secure query included inaccessible field', failure('SELECT FIELDS(STANDARD) FROM Account WITH SECURITY_ENFORCED LIMIT 1'));
            try {
                Database.query('SELECT Id, (SELECT Id FROM Contacts) FROM Account WITH USER_MODE');
                Assert.fail('child');
            } catch (QueryException e) {
                Assert.isTrue(e.getMessage().startsWith('Didn\'t understand relationship \'Contacts\' in FROM part of query call.'), e.getMessage());
                Assert.isTrue(e.getInaccessibleFields().get('Contact').contains('AccountId'));
            }
            try {
                Database.query('SELECT Id FROM Account WHERE Id IN (SELECT AccountId FROM Contact) WITH USER_MODE');
                Assert.fail('semi join');
            } catch (QueryException e) { Assert.areEqual(0, e.getInaccessibleFields().size()); }
        }
    }

    @IsTest
    static void recordAccess() {
        User u = makeUser('a', 'Standard User');
        User other = makeUser('b', 'Standard User');
        User reader = makeUser('c', 'Read Only');
        Assert.areEqual('Editre---', access(u.Id, u.Id));
        Assert.areEqual('Readr----', access(u.Id, other.Id));
        Assert.areEqual('Allre--a', access(UserInfo.getUserId(), other.Id));
        Assert.areEqual('Allre-ta', access(u.Id, u.ProfileId));
        Account mine = new Account(Name = 'm', OwnerId = reader.Id);
        insert mine;
        Assert.areEqual('Allr---a', access(reader.Id, mine.Id));
        System.runAs(u) {
            Assert.areEqual('none', access(other.Id, mine.Id));
            Assert.areEqual('Editre---', access(other.Id, other.Id));
        }
        delete mine;
        Assert.areEqual('None-----', access(UserInfo.getUserId(), mine.Id));
        String tail = ' FROM UserRecordAccess WHERE UserId = \'' + u.Id + '\' AND RecordId = \'' + mine.Id + '\'';
        Assert.areEqual('Cannot filter on a Has*Access field when selecting a result field in addition to RecordId', failure('SELECT RecordId, HasReadAccess' + tail + ' AND HasReadAccess = true'));
        Assert.isTrue(failure('SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId IN (\'' + u.Id + '\') AND RecordId = \'' + mine.Id + '\'').startsWith('Can filter on only UserId'));
        List<Id> ids = new List<Id>();
        for (Integer i = 100; i < 301; i++) ids.add('001000000000' + i);
        try {
            List<UserRecordAccess> many = [SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :u.Id AND RecordId IN :ids];
            Assert.fail('limit');
        } catch (QueryException e) { Assert.areEqual('Number of records exceeds limit: 200', e.getMessage()); }
    }

    @IsTest
    static void manualShareRules() {
        User u = makeUser('a', 'Standard User');
        User other = makeUser('b', 'Standard User');
        grant(u, new List<String>{ 'WorkOrder' }, new List<String>());
        WorkOrder w = new WorkOrder(Subject = 'w');
        insert w;
        WorkOrderShare owner = [SELECT Id, AccessLevel, RowCause FROM WorkOrderShare WHERE ParentId = :w.Id];
        Assert.areEqual('Owner', owner.RowCause);
        Assert.areEqual('INVALID_ACCESS_LEVEL', outcome(Database.insert(share(w.Id, u.Id, 'All'), false)));
        Assert.areEqual('Custom Object Access: bad value for restricted picklist field: Zed', Database.insert(share(w.Id, u.Id, 'Zed'), false).getErrors()[0].getMessage());
        Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(Database.insert(share(w.Id, UserInfo.getUserId(), 'Read'), false)));
        Assert.areEqual('REQUIRED_FIELD_MISSING', outcome(Database.insert(share(w.Id, null, 'Read'), false)));
        Assert.areEqual('invalid parent id', Database.insert(share(null, u.Id, 'Read'), false).getErrors()[0].getMessage());
        WorkOrderShare reserved = share(w.Id, u.Id, 'Read');
        reserved.RowCause = 'Owner';
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', outcome(Database.insert(reserved, false)));
        Assert.areEqual(StatusCode.DELETE_FAILED, Database.delete(owner, false).getErrors()[0].getStatusCode());

        WorkOrderShare first = share(w.Id, u.Id, 'Read');
        insert first;
        Assert.areEqual('Readr----', access(u.Id, w.Id));
        WorkOrderShare again = share(w.Id, u.Id, 'Edit');
        insert again;
        Assert.areEqual(first.Id, again.Id);
        Assert.areEqual('Editre---', access(u.Id, w.Id));
        System.runAs(u) {
            Assert.areEqual(1, [SELECT COUNT() FROM WorkOrder WHERE Id = :w.Id]);
            Assert.areEqual('INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY', outcome(Database.insert(share(w.Id, other.Id, 'Read'), false, AccessLevel.SYSTEM_MODE)));
        }
        delete w;
        Assert.areEqual(0, [SELECT COUNT() FROM WorkOrderShare WHERE ParentId = :w.Id]);
        undelete w;
        Assert.areEqual(2, [SELECT COUNT() FROM WorkOrderShare WHERE ParentId = :w.Id]);
        update new WorkOrder(Id = w.Id, OwnerId = other.Id);
        Assert.areEqual(1, [SELECT COUNT() FROM WorkOrderShare WHERE ParentId = :w.Id]);
    }

    @IsTest
    static void hierarchy() {
        User boss = makeUser('a', 'Standard User');
        User rep = makeUser('b', 'Standard User');
        grant(boss, new List<String>{ 'WorkOrder' }, new List<String>());
        UserRole top = new UserRole(Name = 'w19top');
        UserRole low = new UserRole(Name = 'w19low');
        Group open = new Group(Name = 'w19open');
        Group closed = new Group(Name = 'w19closed', DoesIncludeBosses = false);
        Group inner = new Group(Name = 'w19inner');
        Group queue = new Group(Name = 'w19queue', Type = 'Queue');
        System.runAs(new User(Id = UserInfo.getUserId())) {
            insert top;
            low.ParentRoleId = top.Id;
            insert low;
            update new List<User>{ new User(Id = boss.Id, UserRoleId = top.Id), new User(Id = rep.Id, UserRoleId = low.Id) };
            insert new List<Group>{ open, closed, inner, queue };
            insert new QueueSobject(QueueId = queue.Id, SobjectType = 'WorkOrder');
            insert new List<GroupMember>{
                new GroupMember(GroupId = inner.Id, UserOrGroupId = rep.Id), new GroupMember(GroupId = open.Id, UserOrGroupId = inner.Id),
                new GroupMember(GroupId = closed.Id, UserOrGroupId = rep.Id), new GroupMember(GroupId = queue.Id, UserOrGroupId = rep.Id) };
            Assert.areEqual('CIRCULAR_DEPENDENCY', outcome(Database.insert(new GroupMember(GroupId = inner.Id, UserOrGroupId = open.Id), false)));
        }
        List<Group> roleGroups = [SELECT Type, Name FROM Group WHERE RelatedId = :low.Id ORDER BY Type];
        Assert.areEqual(2, roleGroups.size());
        Assert.areEqual('RoleAndSubordinatesInternal', roleGroups[1].Type);
        Assert.isNull(roleGroups[0].Name);
        Assert.areEqual(roleGroups[1].Id, [SELECT Id FROM Group WHERE RelatedId = :low.Id AND Type = 'RoleAndSubordinates'].Id);

        List<WorkOrder> orders = new List<WorkOrder>{ new WorkOrder(Subject = '1'), new WorkOrder(Subject = '2'), new WorkOrder(Subject = '3'), new WorkOrder(Subject = '4', OwnerId = queue.Id) };
        insert orders;
        insert new List<WorkOrderShare>{ share(orders[0].Id, open.Id, 'Read'), share(orders[1].Id, closed.Id, 'Read'), share(orders[2].Id, roleGroups[0].Id, 'Read') };
        Assert.areEqual('Readr----', access(boss.Id, orders[0].Id));
        Assert.areEqual('None-----', access(boss.Id, orders[1].Id));
        Assert.areEqual('Readr----', access(boss.Id, orders[2].Id));
        Assert.areEqual('Allredta', access(boss.Id, orders[3].Id));

        Event hidden = new Event(Subject = 'e', OwnerId = rep.Id, IsPrivate = true, DurationInMinutes = 5, ActivityDateTime = Datetime.now());
        insert hidden;
        Contact loose = new Contact(LastName = 'c', OwnerId = rep.Id);
        insert loose;
        Assert.areEqual('None-----', access(boss.Id, hidden.Id));
        Assert.areEqual('None-----', access(boss.Id, loose.Id));
    }
}
