@IsTest
private class CoverageWide7ATest {
    static User makeUser(String profileName) {
        User u = new User(LastName = 'W7', Alias = 'w7a', Email = 'w7a@example.com', Username = 'w7a@example.com',
            TimeZoneSidKey = 'GMT', LocaleSidKey = 'en_US', EmailEncodingKey = 'UTF-8', LanguageLocaleKey = 'en_US',
            ProfileId = [SELECT Id FROM Profile WHERE Name = :profileName WITH SYSTEM_MODE].Id);
        insert as system u;
        return u;
    }

    static User minimal() { return makeUser('Minimum Access - Salesforce'); }

    static void grant(User u) {
        insert as system new PermissionSetAssignment(AssigneeId = u.Id, PermissionSetId = [SELECT Id FROM PermissionSet WHERE Name = 'Wide7A_Access' WITH SYSTEM_MODE].Id);
    }

    static CoverageVault__c vault() {
        CoverageVault__c v = new CoverageVault__c(Name = 'V', Code__c = '1', Needed__c = 'n', Open__c = 'open', Hidden__c = 'hidden');
        insert as system v;
        return v;
    }

    class Probe {
        Integer count(String soql) { return Database.query(soql).size(); }
    }

    @IsTest
    static void organizationReportsDefaults() {
        Organization o = [SELECT DefaultAccountAccess, DefaultLeadAccess, DefaultCampaignAccess, DefaultCalendarAccess FROM Organization];
        Assert.areEqual('Edit', o.DefaultAccountAccess);
        Assert.areEqual('ReadEditTransfer', o.DefaultLeadAccess);
        Assert.areEqual('All', o.DefaultCampaignAccess);
        Assert.areEqual('HideDetailsInsert', o.DefaultCalendarAccess);
        EntityDefinition e = [SELECT InternalSharingModel, ExternalSharingModel FROM EntityDefinition WHERE QualifiedApiName = 'Account'];
        Assert.areEqual('ReadWrite', e.InternalSharingModel);
        Assert.areEqual('Private', e.ExternalSharingModel);
    }

    @IsTest
    static void plainQueriesUseUserMode() {
        Account a = new Account(Name = 'A');
        insert a;
        String soql = 'SELECT Id FROM Account';
        System.runAs(minimal()) {
            Integer denied = 0;
            try { Integer n = [SELECT COUNT() FROM Account]; } catch (SecurityException e) { denied++; Assert.areEqual('Access to entity \'Account\' denied', e.getMessage()); }
            try { List<Account> rows = [SELECT Id FROM Account]; } catch (QueryException e) { denied++; }
            try { Account row = [SELECT Id FROM Account WHERE Id = :a.Id]; } catch (QueryException e) { denied++; }
            try { List<AggregateResult> rows = [SELECT Name, COUNT(Id) FROM Account GROUP BY Name]; } catch (QueryException e) { denied++; }
            try { Database.query(soql); } catch (QueryException e) { denied++; }
            try { new Probe().count(soql); } catch (QueryException e) { denied++; }
            try { Database.countQuery('SELECT COUNT() FROM Account'); } catch (SecurityException e) { denied++; }
            try { Database.queryWithBinds('SELECT COUNT(Id) n FROM Account WHERE Name = :n', new Map<String, Object>{ 'n' => 'A' }, AccessLevel.USER_MODE); } catch (QueryException e) { denied++; }
            try { Database.getQueryLocator(soql); } catch (QueryException e) { denied++; }
            try { Database.getQueryLocator([SELECT Id FROM Account]); } catch (QueryException e) { denied++; }
            Assert.areEqual(10, denied);
            Assert.areEqual(1, [SELECT COUNT() FROM Account WITH SYSTEM_MODE]);
            Assert.areEqual(1, Database.query(soql, AccessLevel.SYSTEM_MODE).size());
            Assert.areEqual(1, Database.countQuery('SELECT COUNT() FROM Account', AccessLevel.SYSTEM_MODE));
        }
    }

    @IsTest
    static void plainDmlUsesUserMode() {
        Account a = new Account(Name = 'A');
        insert a;
        System.runAs(minimal()) {
            Integer denied = 0;
            Integer before = Limits.getDmlStatements();
            try { insert new Account(Name = 'B'); } catch (SecurityException e) { denied++; }
            Assert.areEqual(before + 1, Limits.getDmlStatements());
            try { update a; } catch (SecurityException e) { denied++; }
            try { delete new List<Account>{ a }; } catch (SecurityException e) { denied++; }
            try { Database.insert(new Account(Name = 'B')); } catch (SecurityException e) { denied++; }
            try { Database.update(a, true); } catch (SecurityException e) { denied++; }
            Assert.areEqual(5, denied);
            Assert.isFalse(Database.delete(a.Id, false).isSuccess());
            Assert.isFalse(Database.upsert(a, false).isSuccess());
            Assert.isTrue(Database.update(a, AccessLevel.SYSTEM_MODE).isSuccess());
            a.Name = 'C';
            update as system a;
            if (true) upsert as system new CoverageVault__c(Code__c = '2', Needed__c = 'n') Code__c;
        }
        Assert.areEqual('C', [SELECT Name FROM Account].Name);
    }

    @IsTest
    static void deniedFieldsAreListed() {
        CoverageVault__c v = vault();
        System.runAs(makeUser('Coverage Clerk')) {
            CoverageVault__c change = new CoverageVault__c(Id = v.Id, Locked__c = 'x');
            Database.Error error = Database.update(change, false).getErrors()[0];
            Assert.areEqual(StatusCode.CANNOT_INSERT_UPDATE_ACTIVATE_ENTITY, error.getStatusCode());
            Assert.areEqual('Operation failed due to fields being inaccessible on Sobject CoverageVault__c, check errors on Exception or Result!  fieldNames: Locked__c', error.getMessage());
            String message;
            try { update change; } catch (DmlException e) { message = e.getMessage(); }
            Assert.areEqual('Operation failed due to fields being inaccessible on Sobject CoverageVault__c, check errors on Exception or Result!', message);
        }
    }

    @IsTest
    static void metadataAndAllFieldsNeedGrants() {
        vault();
        User u = minimal();
        System.runAs(u) {
            Assert.isFalse(Schema.SObjectType.CoverageMeta__mdt.isAccessible());
            Assert.isFalse(Schema.SObjectType.SetupAuditTrail.isAccessible());
            Boolean denied = false;
            try { Integer n = [SELECT COUNT() FROM CoverageMeta__mdt]; } catch (SecurityException e) { denied = true; }
            Assert.isTrue(denied);
        }
        grant(u);
        System.runAs(u) {
            Assert.isTrue(Schema.SObjectType.CoverageMeta__mdt.isAccessible());
            Assert.isFalse(Schema.SObjectType.Wide4Meta__mdt.isAccessible());
            Assert.isTrue(Schema.SObjectType.SetupAuditTrail.isAccessible());
            Assert.areEqual('hidden', [SELECT Hidden__c FROM CoverageVault__c].Hidden__c);
            Assert.isFalse(CoverageVault__c.Hidden__c.getDescribe().isUpdateable());
            String refusal;
            try { insert new CoverageVault__c(Name = 'x', Needed__c = 'n'); } catch (TypeException e) { refusal = e.getMessage(); }
            Assert.areEqual('DML operation INSERT not allowed on CoverageVault__c', refusal);
            Assert.areEqual('DML operation DELETE not allowed on CoverageVault__c', Database.delete([SELECT Id FROM CoverageVault__c], false)[0].getErrors()[0].getMessage());
        }
    }

    @IsTest
    static void readOnlyProfileReads() {
        System.runAs(makeUser('Read Only')) {
            Assert.isTrue(Schema.SObjectType.Account.isAccessible());
            Assert.isFalse(Schema.SObjectType.Account.isCreateable());
            Assert.isTrue(Account.Phone.getDescribe().isAccessible());
        }
    }

    @IsTest
    static void filesNeedAccessToTheirParent() {
        Account a = new Account(Name = 'A');
        insert a;
        System.runAs(minimal()) {
            ContentVersion v = new ContentVersion(Title = 't', PathOnClient = 't.txt', VersionData = Blob.valueOf('x'), FirstPublishLocationId = a.Id);
            Database.Error error = Database.insert(v, false).getErrors()[0];
            Assert.areEqual(StatusCode.INSUFFICIENT_ACCESS_ON_CROSS_REFERENCE_ENTITY, error.getStatusCode());
            Assert.areEqual('insufficient access rights on entity: Account', error.getMessage());
        }
    }

    @IsTest
    static void undeleteRespectsSharing() {
        Account a = new Account(Name = 'A');
        Lead l = new Lead(LastName = 'L', Company = 'C');
        insert a;
        insert l;
        delete a;
        User u = makeUser('Standard User');
        UserRecordAccess access = [SELECT RecordId, MaxAccessLevel, HasDeleteAccess FROM UserRecordAccess WHERE UserId = :u.Id AND RecordId = :l.Id];
        Assert.areEqual('Transfer', access.MaxAccessLevel);
        Assert.isTrue(access.HasDeleteAccess);
        System.runAs(u) {
            Assert.areEqual('insufficient access rights on object id', Database.undelete(a, false, AccessLevel.SYSTEM_MODE).getErrors()[0].getMessage());
            Assert.isFalse(Database.undelete(a, false).isSuccess());
        }
    }
}
