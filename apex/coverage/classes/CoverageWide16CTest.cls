@IsTest
private class CoverageWide16CTest {
    @IsTest
    static void customObjectDescribe() {
        Schema.DescribeSObjectResult d = Wide16C__c.SObjectType.getDescribe();
        Assert.isFalse(d.isMergeable());
        Assert.isFalse(d.isSearchable());
        Schema.DescribeFieldResult idField = Wide16C__c.Id.getDescribe();
        Assert.areEqual('Record ID', idField.getLabel());
        Assert.areEqual(0, idField.getPrecision());
        Assert.isFalse(idField.isNillable());
        Assert.isTrue(idField.isDefaultedOnCreate());
        Assert.areEqual(80, Wide16C__c.Name.getDescribe().getLength());
        Assert.isFalse(Wide16C__c.Num__c.getDescribe().isGroupable());
        Assert.isTrue(Wide16C__c.Ta__c.getDescribe().isGroupable());
        Assert.isFalse(Wide16C__c.Chk__c.getDescribe().isAggregatable());
        Assert.areEqual(18, Wide16C__c.Frm__c.getDescribe().getPrecision());
        Assert.isTrue(Wide16C__c.Acc__c.getDescribe().isSearchPrefilterable());
        Assert.areEqual('Schema.PicklistEntry[getLabel=Alpha;getValue=a;isActive=true;isDefaultValue=false;]',
            String.valueOf(Wide16C__c.Pk__c.getDescribe().getPicklistValues()[0]));
        Assert.isTrue(String.valueOf(d).startsWith('Schema.DescribeSObjectResult['));
    }

    @IsTest
    static void compoundFields() {
        Schema.DescribeFieldResult geo = Wide16C__c.Geo__c.getDescribe();
        Assert.areEqual(Schema.DisplayType.LOCATION, geo.getType());
        Assert.isFalse(geo.isFilterable());
        Assert.isFalse(geo.isCreateable());
        Schema.DescribeFieldResult lat = Wide16C__c.Geo__Latitude__s.getDescribe();
        Assert.areEqual('Geo (Latitude)', lat.getLabel());
        Assert.areEqual('Geo__c', lat.getCompoundFieldName());
        Assert.areEqual(3, lat.getScale());
        Assert.areEqual(6, lat.getPrecision());
        Assert.areEqual('BillingAddress', Account.BillingStreet.getDescribe().getCompoundFieldName());
    }

    @IsTest
    static void schemaErrors() {
        String message;
        try { Account.SObjectType.newSObject('003000000000001'); } catch (SObjectException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid Id for Account', message);
        try { Schema.describeSObjects(new List<String>{ 'Nope__c' }); } catch (InvalidParameterValueException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid sobject provided. The Schema.describeSObject() methods does not support the Nope__c sobject as a parameter. The sobject provided does not exist.', message);
    }

    @IsTest
    static void reflection() {
        Assert.areEqual('Id', Id.class.getName());
        Assert.areEqual('Schema.SObjectType', Schema.SObjectType.class.getName());
        Assert.areEqual('Messaging.SingleEmailMessage', Messaging.SingleEmailMessage.class.getName());
        Assert.areEqual('System.Iterable', Type.forName('Iterable<String>').getName());
        Assert.isTrue(Type.forName('Iterable<String>').isAssignableFrom(Type.forName('List<String>')));
        Assert.areEqual('', String.class.newInstance());
        Assert.isNull(Type.forName(' Account'));
        String message;
        try { Type.forName(null); } catch (NullPointerException e) { message = e.getMessage(); }
        Assert.areEqual('Attempt to de-reference a null object', message);
        try { SObject.class.newInstance(); } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('SObject cannot be constructed', message);
        try { Integer.class.newInstance(); } catch (TypeException e) { message = e.getMessage(); }
        Assert.areEqual('Integer does not have a no-arg constructor', message);
    }

    @IsTest
    static void cacheValidation() {
        String message;
        try { Cache.Org.getPartition('local.Missing16'); } catch (Cache.Org.OrgCacheException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid partition - partition \'local.Missing16\' does not exist.', message);
        Cache.OrgPartition part = Cache.Org.getPartition('local.wide16c');
        Assert.areEqual('local.Wide16C', part.getName());
        try { part.put('a-b', 1); } catch (Cache.InvalidParamException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid Key, Key cannot be null or empty and must be alphanumeric', message);
        try { part.put('k', null); } catch (Cache.InvalidParamException e) { message = e.getMessage(); }
        Assert.areEqual('Value cannot be null', message);
        try { part.put('k', 1, 10); } catch (Cache.Org.OrgCacheException e) { message = e.getMessage(); }
        Assert.areEqual('Failed Cache.Org.put() for key \'k\': Organization Cache TTL, 10, below minimum allowed: 300 secs', message);
        try { Cache.Session.getPartition('local.Wide16C').put('k', 1, 30000); } catch (Cache.Org.OrgCacheException e) { message = e.getMessage(); }
        Assert.areEqual('Failed Cache.Session.put() for key \'k\': Session Cache TTL, 30000, above maximum allowed: 28800 secs', message);
    }

    @IsTest
    static void customSettings() {
        insert new CoverageSetting__c(Flag__c = 'x', SetupOwnerId = UserInfo.getOrganizationId());
        CoverageSetting__c saved = [SELECT Name, SetupOwnerId FROM CoverageSetting__c];
        Assert.areEqual(UserInfo.getOrganizationId(), saved.SetupOwnerId);
        Assert.areEqual('Coverage Setting (Organization)', saved.Name);
        Assert.isNull(CoverageSetting__c.getInstance().CreatedDate);
        Assert.areEqual(StatusCode.DUPLICATE_VALUE, Database.insert(new CoverageSetting__c(), false).getErrors()[0].getStatusCode());
        Assert.areEqual(StatusCode.REQUIRED_FIELD_MISSING, Database.insert(new CoverageListSetting__c(), false).getErrors()[0].getStatusCode());
        String message;
        try { CoverageSetting__c.getValues('abc'); } catch (InvalidParameterValueException e) { message = e.getMessage(); }
        Assert.areEqual('Invalid SetupOwner for Custom Settings: abc', message);
        Assert.isFalse(CoverageSetting__c.SObjectType.getDescribe().fields.getMap().containsKey('OwnerId'));
    }

    @IsTest
    static void customMetadata() {
        Assert.areEqual(255, Wide16CMd__mdt.getInstance('One').L__c.length());
        Assert.isFalse(Wide16CMd__mdt.SObjectType.getDescribe().isCreateable());
        List<Wide16CMd__mdt> rows = [SELECT Id FROM Wide16CMd__mdt];
        Assert.areEqual(0, Limits.getQueries());
        Assert.areEqual(1, Limits.getQueryRows());
        Assert.areEqual(300, [SELECT L__c FROM Wide16CMd__mdt].L__c.length());
    }

    @IsTest
    static void limits() {
        Account a = new Account(Name = 'a');
        Account b = new Account(Name = 'b');
        insert new List<Account>{ a, b };
        insert new Contact(LastName = 'c', AccountId = a.Id);
        List<Account> rows = [SELECT Id, (SELECT Id FROM Contacts) FROM Account];
        Assert.areEqual(3, Limits.getQueryRows());
        Search.query('FIND \'zz\' RETURNING Account');
        merge a b;
        Assert.areEqual(1, Limits.getQueries());
        Assert.areEqual(1, Limits.getSoslQueries());
    }
}
