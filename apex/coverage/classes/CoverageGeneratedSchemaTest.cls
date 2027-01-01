@IsTest
private class CoverageGeneratedSchemaTest {
    @IsTest
    static void contactPointObjectsRoundTrip() {
        Individual person = new Individual(FirstName = 'Ada', LastName = 'Lovelace', BirthDate = Date.newInstance(1990, 1, 2));
        insert person;
        ContactPointAddress address = new ContactPointAddress(Name = 'Home', ParentId = person.Id, City = 'London', IsPrimary = true, PreferenceRank = 1);
        insert address;
        ContactPointEmail mail = new ContactPointEmail(ParentId = person.Id, EmailAddress = 'ada@example.com', IsPrimary = true);
        insert mail;
        ContactPointConsent consent = new ContactPointConsent(Name = 'Consent', ContactPointId = mail.Id, PartyId = person.Id, PrivacyConsentStatus = 'OptIn');
        insert consent;

        Assert.isTrue(String.valueOf(address.Id).startsWith('8lW'), 'address prefix');
        Assert.areEqual('9Vl', ContactPointEmail.SObjectType.getDescribe().getKeyPrefix(), 'email prefix');
        Assert.areEqual(ContactPointConsent.SObjectType, consent.Id.getSObjectType(), 'consent type from id');

        ContactPointAddress found = [SELECT City, IsPrimary, PreferenceRank, Parent.Name FROM ContactPointAddress WHERE Id = :address.Id];
        Assert.areEqual('London', found.City, 'city');
        Assert.areEqual(true, found.IsPrimary, 'primary');
        Assert.areEqual(1, found.PreferenceRank, 'rank');
        Assert.areEqual('Ada Lovelace', found.Parent.Name, 'compound name');

        ContactPointConsent stored = [SELECT Party.LastName, PrivacyConsentStatus FROM ContactPointConsent WHERE Id = :consent.Id];
        Assert.areEqual('Lovelace', stored.Party.LastName, 'party relationship');
        Assert.areEqual(Schema.DisplayType.EMAIL, ContactPointEmail.EmailAddress.getDescribe().getType(), 'email type');

        Individual withChildren = [SELECT Id, (SELECT EmailAddress FROM ContactPointEmails) FROM Individual WHERE Id = :person.Id];
        Assert.areEqual(1, withChildren.ContactPointEmails.size(), 'child relationship');
    }

    @IsTest
    static void generatedFieldsOnExistingObjects() {
        Datetime start = Datetime.newInstanceGmt(2026, 3, 4, 10, 0, 0);
        Event meeting = new Event(Subject = 'Sync', ActivityDateTime = start, DurationInMinutes = 30);
        insert meeting;
        Event found = [SELECT ActivityDateTime, StartDateTime, EndDateTime, DurationInMinutes, ActivityDate FROM Event WHERE Id = :meeting.Id];
        Assert.areEqual(start, found.ActivityDateTime, 'activity time');
        Assert.areEqual(start, found.StartDateTime, 'start derived');
        Assert.areEqual(start.addMinutes(30), found.EndDateTime, 'end derived');
        Assert.areEqual(30, found.DurationInMinutes, 'duration');
        Assert.areEqual(Schema.DisplayType.DATETIME, Event.ActivityDateTime.getDescribe().getType(), 'datetime type');

        Account acct = new Account(Name = 'Acme', ShippingStreet = '1 Main', Site = 'HQ');
        insert acct;
        Account again = [SELECT ShippingStreet, Site FROM Account WHERE Id = :acct.Id];
        Assert.areEqual('1 Main', again.ShippingStreet, 'shipping street');
        Assert.areEqual('HQ', again.Site, 'site');
    }

    @IsTest
    static void sharedPrefixesResolveThroughStore() {
        Account acct = new Account(Name = 'Acme');
        insert acct;
        Contact person = new Contact(LastName = 'Ng');
        insert person;
        AccountHistory a = new AccountHistory(AccountId = acct.Id, Field = 'Name', NewValue = 'Acme');
        ContactHistory c = new ContactHistory(ContactId = person.Id, Field = 'LastName', NewValue = 'Ng');
        insert a;
        insert c;
        Assert.areEqual('017', ContactHistory.SObjectType.getDescribe().getKeyPrefix(), 'history prefix');
        Assert.areEqual(ContactHistory.SObjectType, c.Id.getSObjectType(), 'contact history owner');
        Assert.areEqual(AccountHistory.SObjectType, a.Id.getSObjectType(), 'account history owner');
        Schema.DescribeSObjectResult d = ContactHistory.SObjectType.getDescribe();
        Assert.areEqual('History', d.getAssociateEntityType(), 'association');
        Assert.areEqual('Contact', d.getAssociateParentEntity(), 'association parent');
        Assert.isNull(Account.SObjectType.getDescribe().getAssociateEntityType(), 'no association');
        Assert.isTrue(Account.SObjectType.getDescribe().isUndeletable(), 'undeletable');
    }

    @IsTest
    static void describeObjectsAreQueryable() {
        EntityDefinition entity = [SELECT QualifiedApiName, KeyPrefix, DurableId FROM EntityDefinition WHERE QualifiedApiName = 'Account'];
        Assert.areEqual('001', entity.KeyPrefix, 'entity prefix');
        List<FieldDefinition> fields = [SELECT QualifiedApiName FROM FieldDefinition WHERE EntityDefinition.QualifiedApiName = 'Account' AND QualifiedApiName = 'Industry'];
        Assert.areEqual(1, fields.size(), 'field definition');

        Account acct = new Account(Name = 'Acme');
        insert acct;
        List<UserRecordAccess> access = [SELECT RecordId, HasReadAccess FROM UserRecordAccess WHERE UserId = :UserInfo.getUserId() AND RecordId = :acct.Id];
        Assert.areEqual(1, access.size(), 'record access');
        Assert.areEqual(true, access[0].HasReadAccess, 'read access');
    }

    @IsTest
    static void changeEventsCarryHeaders() {
        EventBus.ChangeEventHeader header = new EventBus.ChangeEventHeader();
        header.changeType = 'CREATE';
        header.recordIds = new List<String>{ '001000000000001' };
        AccountChangeEvent change = new AccountChangeEvent();
        change.put('ChangeEventHeader', header);
        Assert.isNotNull(change.get('ChangeEventHeader'), 'stored');
        Assert.areEqual(1, header.getRecordIds().size(), 'record ids');
    }

    @IsTest
    static void newSObjectLoadsDefaults() {
        CoverageDescribe__c blank = (CoverageDescribe__c) CoverageDescribe__c.SObjectType.newSObject(null, false);
        Assert.isNull(blank.get('Active__c'), 'no defaults');
        CoverageDescribe__c loaded = (CoverageDescribe__c) CoverageDescribe__c.SObjectType.newSObject(null, true);
        Assert.areEqual(true, loaded.Active__c, 'defaults loaded');
        Assert.areEqual(1, Schema.describeSObjects(new List<String>{ 'Account' }, Schema.SObjectDescribeOptions.DEFERRED).size(), 'describe options');
    }
}
