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
        Assert.isTrue(master.isAvailable(), 'account master available');
        Assert.isTrue(master.isDefaultRecordTypeMapping(), 'account master default mapping');
        Assert.areEqual('012000000000000AAA', String.valueOf(master.getRecordTypeId()), 'account master id');

        Assert.areEqual('Business Account', business.getName(), 'business label');
        Assert.areEqual('Business', business.getDeveloperName(), 'business developer name');
        Assert.isFalse(business.isMaster(), 'business is custom');
        Assert.isTrue(business.isActive(), 'business active');
        Assert.isTrue(business.isAvailable(), 'business available');
        Assert.isFalse(business.isDefaultRecordTypeMapping(), 'business is not the default mapping');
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
}
