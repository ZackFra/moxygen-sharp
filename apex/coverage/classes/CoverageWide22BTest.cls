@IsTest
private class CoverageWide22BTest {
    @IsTest static void describeExtras() {
        Assert.areEqual(SObjectDescribeOptions.FULL, Account.SObjectType.getDescribe(SObjectDescribeOptions.FULL).getSObjectDescribeOption());
        Assert.areEqual(SObjectDescribeOptions.DEFERRED, Account.SObjectType.getDescribe().getSObjectDescribeOption());
        Assert.isFalse(Account.SObjectType.getDescribe().getIsInterface());
        Assert.isTrue(Account.BillingAddress.getDescribe().isQueryByDistance());
        Assert.isTrue(Contact.AccountId.getDescribe().isSearchPrefilterable());
        Assert.areEqual('Name', Contact.FirstName.getDescribe().getCompoundFieldName());
        Assert.isNull(Account.Name.getDescribe().getFilteredLookupInfo());
        try {
            Schema.describeSObjects(new List<String>{ 'Activity' });
            Assert.fail();
        } catch (NoAccessException e) {
            Assert.areEqual('Entity: Activity is not api accessible', e.getMessage());
        }
        Map<String, Schema.SObjectField> fields = Account.SObjectType.getDescribe().fields.getMap();
        fields.clear();
        Assert.isFalse(Account.SObjectType.getDescribe().fields.getMap().isEmpty());
    }

    @IsTest static void recordTypesAndPicklists() {
        Assert.areEqual(0, Group.SObjectType.getDescribe().getRecordTypeInfos().size());
        Assert.isFalse(Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().containsKey('master'));
        Map<String, Object> info = (Map<String, Object>) JSON.deserializeUntyped(JSON.serialize(Account.SObjectType.getDescribe().getRecordTypeInfos()[0]));
        Assert.isTrue(info.containsKey('urls'));
        Assert.isFalse(info.containsKey('info'));
        Assert.isTrue(JSON.serialize(Account.Industry.getDescribe().getPicklistValues()[0]).startsWith('{"active":true,"defaultValue":'));
        Assert.areEqual('Call', Task.Type.getDescribe().getPicklistValues()[0].getValue());
        Assert.areEqual('Manager', CollaborationGroupMember.CollaborationRole.getDescribe().getPicklistValues()[0].getLabel());
        Assert.areEqual(3, AccountShare.AccountAccessLevel.getDescribe().getPicklistValues().size());
    }

    @IsTest static void relationships() {
        Assert.areEqual(2, Lead.OwnerId.getDescribe().getReferenceTo().size());
        Assert.areEqual(Group.SObjectType, Lead.OwnerId.getDescribe().getReferenceTo()[0]);
        Schema.SObjectType note = Note.SObjectType;
        Boolean notes = false;
        for (Schema.ChildRelationship c : Lead.SObjectType.getDescribe().getChildRelationships()) {
            if (c.getRelationshipName() == 'Notes') {
                notes = true;
                Assert.areEqual(note, c.getChildSObject());
                Assert.isTrue(c.isCascadeDelete());
                Assert.areEqual(0, c.getJunctionIdListNames().size());
            }
        }
        Assert.isTrue(notes);
    }

    @IsTest static void options() {
        Database.DMLOptions d = new Database.DMLOptions();
        Assert.areEqual('DMLOptions:[AllowFieldTruncation=null, AssignmentRuleHeader=null, DuplicateRuleHeader=null, EmailHeader=null, LocaleOptions=null, LocalizeErrors=null, OptAllOrNone=null]', String.valueOf(d));
        Assert.isTrue(JSON.serialize(d).startsWith('{"OptAllOrNone":null,"LocalizeErrors":null'));
        Account a = new Account(Name = 'Zq', Website = 'x'.repeat(300));
        d.allowFieldTruncation = true;
        a.setOptions(d);
        Assert.isNotNull(a.clone().getOptions());
        insert a;
        Assert.areEqual(300, a.Website.length());
        Assert.areEqual(255, [SELECT Website FROM Account WHERE Id = :a.Id].Website.length());
        try {
            a.setOptions(null);
            Assert.fail();
        } catch (NullPointerException e) {
            Assert.areEqual('Argument cannot be null.', e.getMessage());
        }
        Database.DMLOptions none;
        try {
            Database.insert(new Account(Name = 'n'), none);
            Assert.fail();
        } catch (NullPointerException e) {
            Assert.areEqual('Argument 2 cannot be null', e.getMessage());
        }
    }

    @IsTest static void results() {
        Database.SaveResult r = Database.insert(new Contact(), false);
        Assert.areEqual('Database.SaveResult[getErrors=(Database.Error[getFields=(LastName);getMessage=Required fields are missing: [LastName];getStatusCode=REQUIRED_FIELD_MISSING;]);getId=null;isSuccess=false;]', String.valueOf(r));
        Assert.areEqual('{"success":false,"errors":[{"statusCode":"REQUIRED_FIELD_MISSING","message":"Required fields are missing: [LastName]","fields":["LastName"]}]}', JSON.serialize(r));
        Database.DeleteResult gone = Database.delete(new Account(Id = '001000000000001'), false);
        Assert.areEqual('INVALID_CROSS_REFERENCE_KEY', String.valueOf(gone.getErrors()[0].getStatusCode()));
        Assert.isNotNull(gone.getId());
        try {
            Database.delete(new Account(), false);
            Assert.fail();
        } catch (ListException e) {
            Assert.areEqual('Invalid id at index 0: null', e.getMessage());
        }
        try {
            Database.insert(new List<Account>{ null }, false);
            Assert.fail();
        } catch (ListException e) {
            Assert.areEqual('DML statement found null SObject at position 0', e.getMessage());
        }
        Assert.areEqual('Select an account.', Database.insert(new Order(), false).getErrors()[0].getMessage());
    }

    @IsTest static void upsertKeys() {
        Contact c = new Contact(LastName = 'Zc', Email = 'zc@example.com');
        insert c;
        Database.UpsertResult missing = Database.upsert(new Contact(Id = c.Id, Title = 't'), Contact.Email, false);
        Assert.areEqual('Email not specified', missing.getErrors()[0].getMessage());
        Database.UpsertResult fresh = Database.upsert(new Contact(Id = c.Id, Email = 'new@example.com'), Contact.Email, false);
        Assert.areEqual('cannot specify Id in an insert call', fresh.getErrors()[0].getMessage());
        Contact bad = new Contact(Email = 'zc@example.com', LastName = null);
        Database.UpsertResult failed = Database.upsert(bad, Contact.Email, false);
        Assert.areEqual(c.Id, failed.getId());
        Assert.isNull(bad.Id);
        Schema.SObjectField phone = Account.SObjectType.getDescribe().fields.getMap().get('Phone');
        try {
            Database.upsert(new Account(Name = 'n'), phone);
            Assert.fail();
        } catch (SObjectException e) {
            Assert.isTrue(e.getMessage().startsWith('Invalid field for upsert'));
        }
    }
}
