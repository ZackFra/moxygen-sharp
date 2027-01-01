@IsTest
private class CoverageRecordTypeTest {
    @IsTest
    static void accountDescribeKeepsMasterAndCustomTypes() {
        Schema.DescribeSObjectResult accountDescribe = Account.SObjectType.getDescribe();
        Map<String, Schema.RecordTypeInfo> byDeveloper = accountDescribe.getRecordTypeInfosByDeveloperName();
        Map<String, Schema.RecordTypeInfo> byName = accountDescribe.getRecordTypeInfosByName();
        Map<Id, Schema.RecordTypeInfo> byId = accountDescribe.getRecordTypeInfosById();

        Schema.RecordTypeInfo master = byDeveloper.get('Master');
        Schema.RecordTypeInfo business = byDeveloper.get('Business');
        Schema.RecordTypeInfo legacy = byDeveloper.get('Legacy');

        Assert.areEqual('Master', master.getName(), 'account master name');
        Assert.areEqual('Master', master.getDeveloperName(), 'account master developer name');
        Assert.isTrue(master.isMaster(), 'account master flag');
        Assert.isTrue(master.isActive(), 'account master active');
        Assert.isFalse(master.isAvailable(), 'account master is not assigned on the current profile');
        Assert.isFalse(master.isDefaultRecordTypeMapping(), 'account master is not the profile default mapping');
        Assert.areEqual('012000000000000AAA', String.valueOf(master.getRecordTypeId()), 'account master id');

        Assert.areEqual('Business Account', business.getName(), 'business label');
        Assert.areEqual('Business', business.getDeveloperName(), 'business developer name');
        Assert.isFalse(business.isMaster(), 'business is custom');
        Assert.isTrue(business.isActive(), 'business active');
        Assert.isTrue(business.isAvailable(), 'business available');
        Assert.isTrue(business.isDefaultRecordTypeMapping(), 'business is the profile default mapping');
        Assert.areNotEqual(master.getRecordTypeId(), business.getRecordTypeId(), 'business id differs from master');
        Assert.isTrue(String.valueOf(business.getRecordTypeId()).startsWith('012'), 'business id prefix');

        Assert.areEqual('Legacy Account', legacy.getName(), 'legacy label');
        Assert.isFalse(legacy.isActive(), 'legacy inactive');
        Assert.isFalse(legacy.isAvailable(), 'inactive type is unavailable');
        Assert.isFalse(legacy.isMaster(), 'legacy is custom');

        Assert.areEqual(business.getRecordTypeId(), byName.get('Business Account').getRecordTypeId(), 'name map uses label');
        Assert.areEqual(master.getRecordTypeId(), byName.get('Master').getRecordTypeId(), 'name map keeps master');
        Assert.areEqual('Business', byId.get(business.getRecordTypeId()).getDeveloperName(), 'id map business');
        Assert.areEqual('Master', byId.get(master.getRecordTypeId()).getDeveloperName(), 'id map master');
        Assert.areEqual(3, byDeveloper.size(), 'master plus two account types');
        Assert.areEqual(3, accountDescribe.getRecordTypeInfos().size(), 'describe list size');
    }

    @IsTest
    static void objectWithoutCustomTypesKeepsMasterOnly() {
        Map<String, Schema.RecordTypeInfo> contactTypes = Contact.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName();
        Assert.areEqual(1, contactTypes.size(), 'contact has only master');
        Schema.RecordTypeInfo master = contactTypes.get('Master');
        Assert.areEqual('Master', master.getName(), 'contact master name');
        Assert.isTrue(master.isMaster(), 'contact master flag');
        Assert.isTrue(master.isAvailable(), 'contact master stays available as the only type');
        Assert.isTrue(master.isDefaultRecordTypeMapping(), 'contact master stays the default mapping');
        Assert.areEqual(master.getRecordTypeId(), Contact.SObjectType.getDescribe().getRecordTypeInfosById().get(master.getRecordTypeId()).getRecordTypeId(), 'contact id map');
    }

    @IsTest
    static void customObjectRecordTypeDescribe() {
        Schema.DescribeSObjectResult invoiceDescribe = Invoice__c.SObjectType.getDescribe();
        Map<String, Schema.RecordTypeInfo> byDeveloper = invoiceDescribe.getRecordTypeInfosByDeveloperName();
        Schema.RecordTypeInfo master = byDeveloper.get('Master');
        Schema.RecordTypeInfo standard = byDeveloper.get('StandardInvoice');

        Assert.isTrue(master.isMaster(), 'invoice master remains');
        Assert.areEqual('Master', master.getName(), 'invoice master name');
        Assert.areEqual('Standard Invoice', standard.getName(), 'invoice type label');
        Assert.areEqual('StandardInvoice', standard.getDeveloperName(), 'invoice type developer name');
        Assert.isTrue(standard.isAvailable(), 'invoice type available');
        Assert.areEqual(standard.getRecordTypeId(), invoiceDescribe.getRecordTypeInfosByName().get('Standard Invoice').getRecordTypeId(), 'invoice name map');
        Assert.areEqual('StandardInvoice', invoiceDescribe.getRecordTypeInfosById().get(standard.getRecordTypeId()).getDeveloperName(), 'invoice id map');
        Assert.areEqual(2, byDeveloper.size(), 'invoice master plus custom type');
    }

    @IsTest
    static void queryAndStoreRecordTypeId() {
        RecordType business = [
            SELECT Id, Name, DeveloperName, SobjectType, IsActive, Description
            FROM RecordType
            WHERE DeveloperName = 'Business' AND SobjectType = 'Account'
            LIMIT 1
        ];
        Assert.areEqual('Business', business.DeveloperName, 'queried developer name');
        Assert.areEqual('Business Account', business.Name, 'queried label');
        Assert.areEqual('Account', business.SobjectType, 'queried sobject type');
        Assert.areEqual(true, business.IsActive, 'queried active');
        Assert.areEqual('Coverage business accounts', business.Description, 'queried description');
        Assert.areEqual(
            Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Business').getRecordTypeId(),
            business.Id,
            'query id matches describe'
        );

        RecordType master = [
            SELECT Id, DeveloperName, SobjectType, IsActive
            FROM RecordType
            WHERE DeveloperName = 'Master' AND SobjectType = 'Account'
            LIMIT 1
        ];
        Assert.areEqual('012000000000000AAA', String.valueOf(master.Id), 'queried account master id');
        Assert.areEqual(true, master.IsActive, 'master active');

        RecordType invoiceType = [
            SELECT Id, DeveloperName, SobjectType
            FROM RecordType
            WHERE DeveloperName = 'StandardInvoice' AND SobjectType = 'Invoice__c'
            LIMIT 1
        ];
        Assert.areEqual('Invoice__c', invoiceType.SobjectType, 'invoice sobject type');

        Account account = new Account(Name = 'Typed', RecordTypeId = business.Id);
        insert account;
        Account stored = [SELECT RecordTypeId FROM Account WHERE Id = :account.Id];
        Assert.areEqual(business.Id, stored.RecordTypeId, 'account stores record type id');

        Invoice__c invoice = new Invoice__c(Name = 'Typed Invoice', RecordTypeId = invoiceType.Id);
        insert invoice;
        Invoice__c storedInvoice = [SELECT RecordTypeId FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual(invoiceType.Id, storedInvoice.RecordTypeId, 'invoice stores record type id');
        Assert.areEqual('IsActive', RecordType.IsActive.getDescribe().getName(), 'record type active token');
    }

    @IsTest
    static void insertAccountWithoutRecordTypeIdGetsDefaultMapping() {
        Id defaultId = defaultAvailableMapping(Account.SObjectType.getDescribe());
        Id businessId = Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Business').getRecordTypeId();
        Assert.areEqual(businessId, defaultId, 'account default is the profile Business mapping');

        Account account = new Account(Name = 'Need Default Record Type');
        insert account;
        Account stored = [SELECT RecordTypeId FROM Account WHERE Id = :account.Id];
        Assert.areEqual(defaultId, stored.RecordTypeId, 'account insert uses default mapping');
        Assert.areEqual(defaultId, account.RecordTypeId, 'inserted account keeps default mapping');
    }

    @IsTest
    static void profileAssignmentMakesBusinessTheAccountDefault() {
        Schema.RecordTypeInfo business = Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Business');
        Schema.RecordTypeInfo legacy = Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Legacy');
        Assert.isTrue(business.isAvailable(), 'profile marks Business visible');
        Assert.isTrue(business.isDefaultRecordTypeMapping(), 'profile marks Business default');
        Assert.isFalse(legacy.isAvailable(), 'profile leaves Legacy unavailable');
        Assert.isFalse(legacy.isActive(), 'legacy stays inactive');

        Account account = new Account(Name = 'Profile Default Account');
        insert account;
        Account stored = [SELECT RecordTypeId FROM Account WHERE Id = :account.Id];
        Assert.areEqual(business.getRecordTypeId(), stored.RecordTypeId, 'blank Account RecordTypeId stores the Business id');
        Assert.areEqual(business.getRecordTypeId(), account.RecordTypeId, 'inserted Account keeps the Business id');

        Contact contact = new Contact(LastName = 'Profile Master Contact');
        insert contact;
        Contact storedContact = [SELECT RecordTypeId FROM Contact WHERE Id = :contact.Id];
        Assert.areEqual(null, storedContact.RecordTypeId, 'contact with only Master still leaves RecordTypeId null');
    }

    @IsTest
    static void insertInvoiceWithoutRecordTypeIdGetsDefaultMapping() {
        Id defaultId = defaultAvailableMapping(Invoice__c.SObjectType.getDescribe());
        Schema.RecordTypeInfo master = Invoice__c.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Master');
        Assert.areEqual(master.getRecordTypeId(), defaultId, 'invoice default mapping is master');
        Assert.isTrue(master.isDefaultRecordTypeMapping(), 'invoice master is the default mapping');
        Assert.isTrue(master.isAvailable(), 'invoice master is available');

        Invoice__c invoice = new Invoice__c(Name = 'Default Invoice');
        insert invoice;
        Invoice__c stored = [SELECT RecordTypeId FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual(defaultId, stored.RecordTypeId, 'invoice insert uses default mapping');
    }

    @IsTest
    static void insertKeepsExplicitRecordTypeId() {
        Id businessId = Account.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('Business').getRecordTypeId();
        Id invoiceTypeId = Invoice__c.SObjectType.getDescribe().getRecordTypeInfosByDeveloperName().get('StandardInvoice').getRecordTypeId();

        Account account = new Account(Name = 'Explicit Business', RecordTypeId = businessId);
        insert account;
        Account storedAccount = [SELECT RecordTypeId FROM Account WHERE Id = :account.Id];
        Assert.areEqual(businessId, storedAccount.RecordTypeId, 'explicit business record type is stored');

        Invoice__c invoice = new Invoice__c(Name = 'Explicit Standard', RecordTypeId = invoiceTypeId);
        insert invoice;
        Invoice__c storedInvoice = [SELECT RecordTypeId FROM Invoice__c WHERE Id = :invoice.Id];
        Assert.areEqual(invoiceTypeId, storedInvoice.RecordTypeId, 'explicit invoice record type is stored');

        storedAccount.Name = 'Explicit Business Updated';
        update storedAccount;
        Account updated = [SELECT RecordTypeId FROM Account WHERE Id = :storedAccount.Id];
        Assert.areEqual(businessId, updated.RecordTypeId, 'update keeps explicit record type');
    }

    @IsTest
    static void objectWithoutCustomRecordTypesLeavesRecordTypeIdNull() {
        Contact contact = new Contact(LastName = 'No Record Types');
        insert contact;
        Contact stored = [SELECT RecordTypeId FROM Contact WHERE Id = :contact.Id];
        Assert.areEqual(null, stored.RecordTypeId, 'contact without custom record types stays null');
    }

    private static Id defaultAvailableMapping(Schema.DescribeSObjectResult describe) {
        for (Schema.RecordTypeInfo info : describe.getRecordTypeInfos()) {
            if (info.isDefaultRecordTypeMapping() && info.isAvailable()) {
                return info.getRecordTypeId();
            }
        }
        return null;
    }
}
