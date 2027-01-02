@IsTest
private class CoverageSecurityTest {
    static User makeUser(String profileName) {
        Profile p = [SELECT Id FROM Profile WHERE Name = :profileName LIMIT 1];
        Integer users = [SELECT COUNT() FROM User WHERE Alias = 'stest'];
        String suffix = users == 0 ? '' : String.valueOf(users);
        User u = new User(FirstName = 'Sec', LastName = 'Tester', Alias = 'stest', Email = 'sec@example.com',
            Username = 'sec.tester' + suffix + '@example.com', TimeZoneSidKey = 'GMT', LocaleSidKey = 'fr_FR',
            EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US', ProfileId = p.Id);
        insert u;
        return u;
    }

    static User clerk() { return makeUser('Coverage Clerk'); }
    static User minimal() { return makeUser('Minimum Access - Salesforce'); }

    static void grant(User u) {
        PermissionSet ps = [SELECT Id FROM PermissionSet WHERE Name = 'Coverage_Vault_Admin'];
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = ps.Id);
    }

    static CoverageVault__c vault(String code) {
        CoverageVault__c v = new CoverageVault__c(Name = 'V' + code, Code__c = code, Needed__c = 'n', Open__c = 'open', Locked__c = 'locked', Hidden__c = 'hidden');
        insert v;
        return v;
    }

    @IsTest
    static void adminKeepsFullAccess() {
        Assert.isTrue(Schema.SObjectType.CoverageVault__c.isDeletable());
        Assert.isTrue(Schema.SObjectType.CoverageVault__c.fields.Hidden__c.isUpdateable());
        CoverageVault__c v = new CoverageVault__c(Name = 'A', Needed__c = 'n', Hidden__c = 'h');
        insert as user v;
        Assert.areEqual('h', [SELECT Hidden__c FROM CoverageVault__c WITH USER_MODE].Hidden__c);
        Assert.areEqual(1, Database.query('SELECT Hidden__c FROM CoverageVault__c', AccessLevel.USER_MODE).size());
        SObjectAccessDecision d = Security.stripInaccessible(AccessType.READABLE, new List<CoverageVault__c>{ v });
        Assert.areEqual(0, d.getRemovedFields().size());
        Assert.areEqual(1, d.getRecords().size());
    }

    @IsTest
    static void runAsSwitchesUser() {
        Id admin = UserInfo.getUserId();
        Id adminProfile = UserInfo.getProfileId();
        User u = clerk();
        System.runAs(u) {
            Assert.areEqual(u.Id, UserInfo.getUserId());
            Assert.areEqual(u.ProfileId, UserInfo.getProfileId());
            Assert.areEqual('sec.tester@example.com', UserInfo.getUserName());
            Assert.areEqual('sec@example.com', UserInfo.getUserEmail());
            Assert.areEqual('Sec Tester', UserInfo.getName());
            Assert.areEqual('fr_FR', UserInfo.getLocale());
            Assert.areEqual('Coverage Clerk', [SELECT Name FROM Profile WHERE Id = :UserInfo.getProfileId()].Name);
            Assert.areEqual('Local', [SELECT FirstName FROM User WHERE Id = :admin].FirstName);
            System.runAs(new User(Id = admin)) {
                Assert.areEqual(admin, UserInfo.getUserId());
                Assert.isTrue(Schema.SObjectType.Lead.isAccessible());
            }
            Assert.areEqual(u.Id, UserInfo.getUserId());
            Contact c = new Contact(LastName = 'Owned');
            insert c;
            Assert.areEqual(u.Id, [SELECT OwnerId FROM Contact WHERE Id = :c.Id].OwnerId);
        }
        Assert.areEqual(admin, UserInfo.getUserId());
        Assert.areEqual(adminProfile, UserInfo.getProfileId());
        try {
            System.runAs(u) { throw new DmlException('boom'); }
        } catch (DmlException e) {
            Assert.areEqual(admin, UserInfo.getUserId());
        }
    }

    @IsTest
    static void describeReflectsProfile() {
        System.runAs(clerk()) {
            Schema.DescribeSObjectResult d = CoverageVault__c.SObjectType.getDescribe();
            Assert.isTrue(d.isAccessible());
            Assert.isTrue(d.isCreateable());
            Assert.isTrue(d.isUpdateable());
            Assert.isFalse(d.isDeletable());
            Assert.isTrue(Schema.SObjectType.Contact.isAccessible());
            Assert.isFalse(Schema.SObjectType.Contact.isCreateable());
            Assert.isFalse(Schema.SObjectType.Lead.isAccessible());
            Assert.isTrue(Schema.SObjectType.User.isAccessible());

            Assert.isTrue(CoverageVault__c.Open__c.getDescribe().isUpdateable());
            Assert.isTrue(CoverageVault__c.Locked__c.getDescribe().isAccessible());
            Assert.isFalse(CoverageVault__c.Locked__c.getDescribe().isCreateable());
            Assert.isFalse(CoverageVault__c.Locked__c.getDescribe().isUpdateable());
            Assert.isFalse(Schema.SObjectType.CoverageVault__c.fields.Hidden__c.isAccessible());
            Assert.isTrue(CoverageVault__c.Needed__c.getDescribe().isCreateable());
            Assert.isTrue(CoverageVault__c.Name.getDescribe().isAccessible());
            Assert.isTrue(CoverageVault__c.Calc__c.getDescribe().isAccessible());
            Assert.isFalse(CoverageVault__c.Calc__c.getDescribe().isUpdateable());
            Assert.isTrue(Contact.Email.getDescribe().isAccessible());
            Assert.isFalse(Contact.Email.getDescribe().isUpdateable());
            Assert.isFalse(Contact.Phone.getDescribe().isAccessible());
            Assert.isTrue(Contact.LastName.getDescribe().isAccessible());
        }
    }

    @IsTest
    static void builtInProfiles() {
        System.runAs(minimal()) {
            Assert.isFalse(Schema.SObjectType.Account.isAccessible());
            Assert.isFalse(Schema.SObjectType.Account.fields.Name.isAccessible());
        }
        System.runAs(makeUser('Standard User')) {
            Assert.isTrue(Schema.SObjectType.Account.isCreateable());
            Assert.isTrue(Schema.SObjectType.Account.fields.Phone.isUpdateable());
            Assert.isTrue(Schema.SObjectType.OpportunityLineItem.isCreateable());
            Assert.isFalse(Schema.SObjectType.CoverageVault__c.isAccessible());
        }
    }

    @IsTest
    static void permissionSetAddsAccess() {
        User u = minimal();
        grant(u);
        System.runAs(u) {
            Assert.isTrue(Schema.SObjectType.CoverageVault__c.isDeletable());
            Assert.isTrue(CoverageVault__c.Hidden__c.getDescribe().isUpdateable());
            Assert.isFalse(CoverageVault__c.Contact__c.getDescribe().isAccessible());
            Assert.isTrue(Account.BillingCity.getDescribe().isUpdateable());
            Assert.isFalse(Account.Phone.getDescribe().isAccessible());
            Assert.isTrue(FeatureManagement.checkPermission('CoverageAccess'));
        }
        Assert.isFalse(FeatureManagement.checkPermission('CoverageAccess'));
    }

    @IsTest
    static void permissionRowsAreQueryable() {
        ObjectPermissions op = [SELECT Parent.Name, SobjectType, PermissionsRead, PermissionsDelete FROM ObjectPermissions
            WHERE Parent.Profile.Name = 'Coverage Clerk' AND SobjectType = 'CoverageVault__c'];
        Assert.isTrue(op.PermissionsRead);
        Assert.isFalse(op.PermissionsDelete);
        Assert.areEqual(0, [SELECT Id FROM ObjectPermissions WHERE Parent.Profile.Name = 'Coverage Clerk' AND SobjectType = 'Lead'].size());
        FieldPermissions fp = [SELECT Field, PermissionsRead, PermissionsEdit FROM FieldPermissions
            WHERE Parent.Profile.Name = 'Coverage Clerk' AND Field = 'CoverageVault__c.Locked__c'];
        Assert.isTrue(fp.PermissionsRead);
        Assert.isFalse(fp.PermissionsEdit);
        PermissionSet ps = [SELECT Label, IsOwnedByProfile, (SELECT Id FROM ObjectPerms), (SELECT Field FROM FieldPerms)
            FROM PermissionSet WHERE Name = 'Coverage_Vault_Admin'];
        Assert.areEqual('Coverage Vault Admin', ps.Label);
        Assert.isFalse(ps.IsOwnedByProfile);
        Assert.areEqual(2, ps.ObjectPerms.size());
        Assert.areEqual(5, ps.FieldPerms.size());
    }

    @IsTest
    static void insertedPermissionRowsApply() {
        User u = minimal();
        PermissionSet ps = new PermissionSet(Name = 'Adhoc', Label = 'Adhoc');
        insert ps;
        insert new ObjectPermissions(ParentId = ps.Id, SobjectType = 'Lead', PermissionsRead = true);
        insert new FieldPermissions(ParentId = ps.Id, SobjectType = 'Lead', Field = 'Lead.Email', PermissionsRead = true);
        insert new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = ps.Id);
        System.runAs(u) {
            Assert.isTrue(Schema.SObjectType.Lead.isAccessible());
            Assert.isTrue(Lead.Email.getDescribe().isAccessible());
            Assert.isFalse(Lead.Phone.getDescribe().isAccessible());
        }
    }

    @IsTest
    static void userModeQueries() {
        User u = clerk();
        // A contact without an account is visible only to its owner.
        Contact c = new Contact(LastName = 'C', Email = 'c@example.com', Phone = '1', OwnerId = u.Id);
        insert c;
        CoverageVault__c v = vault('1');
        v.Contact__c = c.Id;
        update v;
        System.runAs(u) {
            Assert.areEqual('c@example.com', [SELECT Contact__r.Email FROM CoverageVault__c WHERE Open__c = 'open' WITH USER_MODE ORDER BY Locked__c].Contact__r.Email);
            Assert.areEqual(1, [SELECT COUNT() FROM CoverageVault__c WITH USER_MODE]);
            Assert.areEqual(1, [SELECT Id, (SELECT Open__c FROM Vaults__r) FROM Contact WITH USER_MODE][0].Vaults__r.size());
            Assert.areEqual('hidden', [SELECT Hidden__c FROM CoverageVault__c].Hidden__c);
            Assert.areEqual('hidden', [SELECT Hidden__c FROM CoverageVault__c WITH SYSTEM_MODE].Hidden__c);

            Boolean caught = false;
            try {
                List<CoverageVault__c> rows = [SELECT Id, Hidden__c FROM CoverageVault__c WITH USER_MODE];
            } catch (QueryException e) {
                caught = true;
                Assert.isTrue(e.getInaccessibleFields().get('CoverageVault__c').contains('Hidden__c'));
            }
            Assert.isTrue(caught, 'select');
            expectDenied('SELECT Id FROM CoverageVault__c WHERE Hidden__c = \'hidden\'');
            expectDenied('SELECT Id FROM CoverageVault__c ORDER BY Hidden__c');
            expectDenied('SELECT Id FROM CoverageVault__c GROUP BY Hidden__c');
            expectDenied('SELECT Contact__r.Phone FROM CoverageVault__c');
            expectDenied('SELECT Id, (SELECT Hidden__c FROM Vaults__r) FROM Contact');
            expectDenied('SELECT Id FROM Contact WHERE Id IN (SELECT Contact__c FROM CoverageVault__c WHERE Hidden__c != null)');
            expectDenied('SELECT Id FROM Lead');
            expectDenied('SELECT Id FROM Account');
        }
    }

    static void expectDenied(String soql) {
        Boolean caught = false;
        try {
            Database.query(soql, AccessLevel.USER_MODE);
        } catch (QueryException e) {
            caught = true;
        }
        Assert.isTrue(caught, soql);
    }

    @IsTest
    static void otherQueryForms() {
        vault('1');
        System.runAs(clerk()) {
            Integer denied = 0;
            try { Database.countQuery('SELECT COUNT() FROM Lead', AccessLevel.USER_MODE); } catch (SecurityException e) { denied++; }
            try { Database.queryWithBinds('SELECT Hidden__c FROM CoverageVault__c WHERE Name = :n', new Map<String, Object>{ 'n' => 'V1' }, AccessLevel.USER_MODE); } catch (QueryException e) { denied++; }
            try { Database.getQueryLocator('SELECT Hidden__c FROM CoverageVault__c', AccessLevel.USER_MODE); } catch (QueryException e) { denied++; }
            try { Database.getQueryLocator([SELECT Hidden__c FROM CoverageVault__c], AccessLevel.USER_MODE); } catch (QueryException e) { denied++; }
            try { Integer n = [SELECT COUNT() FROM Lead WITH USER_MODE]; } catch (SecurityException e) { denied++; }
            try { List<AggregateResult> a = [SELECT Hidden__c, COUNT(Id) FROM CoverageVault__c WITH USER_MODE GROUP BY Hidden__c]; } catch (QueryException e) { denied++; }
            try { Database.query('SELECT Hidden__c FROM CoverageVault__c WITH USER_MODE'); } catch (QueryException e) { denied++; }
            Assert.areEqual(7, denied);
            Assert.areEqual(1, Database.query('SELECT Hidden__c FROM CoverageVault__c', AccessLevel.SYSTEM_MODE).size());
            Assert.isTrue(Database.getQueryLocator('SELECT Open__c FROM CoverageVault__c', AccessLevel.USER_MODE).iterator().hasNext());
        }
    }

    @IsTest
    static void securityEnforcedQueries() {
        vault('1');
        System.runAs(clerk()) {
            Assert.areEqual(1, [SELECT Open__c FROM CoverageVault__c WHERE Hidden__c = 'hidden' WITH SECURITY_ENFORCED].size());
            Boolean caught = false;
            try {
                List<CoverageVault__c> rows = [SELECT Hidden__c FROM CoverageVault__c WITH SECURITY_ENFORCED];
            } catch (QueryException e) {
                caught = true;
                Assert.isTrue(e.getMessage().contains('Insufficient permissions'));
            }
            Assert.isTrue(caught);
        }
    }

    @IsTest
    static void userModeDmlStatements() {
        CoverageVault__c existing = vault('1');
        System.runAs(clerk()) {
            CoverageVault__c v = new CoverageVault__c(Name = 'Mine', Needed__c = 'n', Open__c = 'a');
            insert as user v;
            Assert.isNotNull(v.Id);
            v.Open__c = 'b';
            update as user v;
            List<CoverageVault__c> many = new List<CoverageVault__c>{ new CoverageVault__c(Name = 'Two', Needed__c = 'n') };
            insert as user many;
            CoverageVault__c keyed = new CoverageVault__c(Code__c = '1', Open__c = 'c');
            upsert as user keyed Code__c;
            update new CoverageVault__c(Id = existing.Id, Locked__c = 'locked');
            if (true) update as user new CoverageVault__c(Id = existing.Id, Open__c = 'd');
            update as system new CoverageVault__c(Id = existing.Id, Hidden__c = 'sys');

            Boolean caught = false;
            try { delete as user v; } catch (TypeException e) { caught = true; }
            Assert.isTrue(caught, 'delete');
            caught = false;
            try { insert as user new Contact(LastName = 'No'); } catch (TypeException e) { caught = true; }
            Assert.isTrue(caught, 'insert');
            caught = false;
            try { update as user new CoverageVault__c(Id = existing.Id, Locked__c = 'x'); } catch (DmlException e) {
                caught = true;
                Assert.areEqual('Locked__c', e.getDmlFieldNames(0)[0]);
            }
            Assert.isTrue(caught, 'field');
        }
        CoverageVault__c stored = [SELECT Open__c, Locked__c, Hidden__c FROM CoverageVault__c WHERE Id = :existing.Id];
        Assert.areEqual('d', stored.Open__c);
        Assert.areEqual('locked', stored.Locked__c);
        Assert.areEqual('sys', stored.Hidden__c);
    }

    @IsTest
    static void userModeDatabaseDml() {
        CoverageVault__c existing = vault('1');
        List<Contact> pair = new List<Contact>{ new Contact(LastName = 'One'), new Contact(LastName = 'Two') };
        insert pair;
        User u = clerk();
        System.runAs(u) {
            Boolean mergeDenied = false;
            try { Database.merge(pair[0], pair[1], AccessLevel.USER_MODE); } catch (SecurityException e) { mergeDenied = true; }
            Assert.isTrue(mergeDenied, 'merge');
            Assert.isFalse(Database.merge(pair[0], pair[1], false, AccessLevel.USER_MODE).isSuccess());
            CoverageVault__c v = new CoverageVault__c(Name = 'Mine', Needed__c = 'n');
            Assert.isTrue(Database.insert(v, AccessLevel.USER_MODE).isSuccess());
            v.Open__c = 'x';
            Assert.isTrue(Database.update(v, true, AccessLevel.USER_MODE).isSuccess());
            Assert.isFalse(Database.upsert(new CoverageVault__c(Code__c = '1', Open__c = 'y'), CoverageVault__c.Code__c, AccessLevel.USER_MODE).isCreated());

            Boolean caught = false;
            try { Database.insert(new Contact(LastName = 'No'), AccessLevel.USER_MODE); } catch (TypeException e) { caught = true; }
            Assert.isTrue(caught);
            caught = false;
            try { Database.delete(v, AccessLevel.USER_MODE); } catch (TypeException e) { caught = true; }
            Assert.isTrue(caught);

            List<Database.SaveResult> results = Database.update(new List<CoverageVault__c>{
                new CoverageVault__c(Id = existing.Id, Locked__c = 'nope'),
                new CoverageVault__c(Id = v.Id, Open__c = 'ok')
            }, false, AccessLevel.USER_MODE);
            Assert.isFalse(results[0].isSuccess());
            Assert.areEqual('Locked__c', results[0].getErrors()[0].getFields()[0]);
            Assert.isTrue(results[1].isSuccess());
            Database.DeleteResult denied = Database.delete(v.Id, false, AccessLevel.USER_MODE);
            Assert.isFalse(denied.isSuccess());
            Assert.areEqual(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, denied.getErrors()[0].getStatusCode());
            Assert.areEqual('DML operation DELETE not allowed on CoverageVault__c', denied.getErrors()[0].getMessage());
            Database.SaveResult blocked = Database.insert(new Contact(LastName = 'No'), false, AccessLevel.USER_MODE);
            Assert.areEqual(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, blocked.getErrors()[0].getStatusCode());
            Assert.isTrue(Database.update(new CoverageVault__c(Id = existing.Id, Hidden__c = 'sys'), AccessLevel.SYSTEM_MODE).isSuccess());
        }
        Assert.areEqual('sys', [SELECT Hidden__c FROM CoverageVault__c WHERE Id = :existing.Id].Hidden__c);
        grant(u);
        update new CoverageVault__c(Id = existing.Id, OwnerId = u.Id);
        System.runAs(u) {
            Assert.isTrue(Database.delete(existing, AccessLevel.USER_MODE).isSuccess());
            Assert.isTrue(Database.undelete(existing, AccessLevel.USER_MODE).isSuccess());
        }
    }

    @IsTest
    static void stripsInaccessibleFields() {
        Contact c = new Contact(LastName = 'C', Email = 'c@example.com', Phone = '1');
        insert c;
        CoverageVault__c v = vault('1');
        v.Contact__c = c.Id;
        update v;
        List<CoverageVault__c> rows = [SELECT Open__c, Locked__c, Hidden__c, Contact__r.Email, Contact__r.Phone FROM CoverageVault__c];
        List<Contact> parents = [SELECT Id, (SELECT Open__c, Hidden__c FROM Vaults__r) FROM Contact];
        System.runAs(clerk()) {
            SObjectAccessDecision d = Security.stripInaccessible(AccessType.READABLE, rows);
            CoverageVault__c safe = (CoverageVault__c) d.getRecords()[0];
            Assert.areEqual('open', safe.Open__c);
            Assert.isFalse(safe.isSet('Hidden__c'));
            Assert.isTrue(rows[0].isSet('Hidden__c'));
            Assert.areEqual('c@example.com', safe.Contact__r.Email);
            Assert.isTrue(d.getRemovedFields().get('CoverageVault__c').contains('Hidden__c'));
            Assert.isTrue(d.getRemovedFields().get('Contact').contains('Phone'));
            Set<Integer> changed = d.getModifiedIndexes();
            Assert.isTrue(changed.contains(0));

            SObjectAccessDecision kids = Security.stripInaccessible(AccessType.READABLE, parents);
            Contact parent = (Contact) kids.getRecords()[0];
            Assert.isFalse(parent.Vaults__r[0].isSet('Hidden__c'));

            List<CoverageVault__c> writable = Security.stripInaccessible(AccessType.UPDATABLE, new List<CoverageVault__c>{ v }).getRecords();
            Assert.areEqual(v.Id, writable[0].Id);
            Assert.isFalse(writable[0].isSet('Locked__c'));
            update as user writable;

            List<Contact> contacts = new List<Contact>{ new Contact(LastName = 'X') };
            Boolean caught = false;
            try { Security.stripInaccessible(AccessType.CREATABLE, contacts); } catch (NoAccessException e) { caught = true; }
            Assert.isTrue(caught);
            SObjectAccessDecision lenient = Security.stripInaccessible(AccessType.CREATABLE, contacts, false);
            Assert.isTrue(lenient.getRemovedFields().get('Contact').contains('LastName'));
        }
    }
}
