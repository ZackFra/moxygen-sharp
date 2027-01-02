@IsTest
private class CoverageWide8BTest {
    static Boolean isRecord(Object v) {
        return v instanceof SObject && !(v instanceof List<Object>);
    }
    static Boolean isAgg(SObject rec) {
        return rec instanceof AggregateResult;
    }
    static Object agg(SObject rec) {
        return ((AggregateResult) rec).get('c');
    }
    @IsTest
    static void aggregates() {
        Account a = new Account(Name = 'Acme');
        insert a;
        insert new Contact(LastName = 'Jones', AccountId = a.Id);
        List<AggregateResult> rows = [SELECT LastName n, COUNT(Id) c, MAX(Email) m FROM Contact GROUP BY LastName];
        Object v = rows[0];
        Assert.isTrue(isRecord(v));
        Assert.isTrue(v instanceof AggregateResult);
        SObject s = (SObject) v;
        Assert.isTrue(isAgg(s));
        Assert.areEqual(1, agg(s));
        AggregateResult g = (AggregateResult) s;
        Assert.areEqual('Jones', g.get('N'));
        Assert.isTrue(g.getPopulatedFieldsAsMap().containsKey('m'));
        Assert.isTrue(s.getPopulatedFieldsAsMap().containsKey('m'));
        String err;
        try { g.get('missing'); } catch (SObjectException e) { err = e.getMessage(); }
        Assert.areEqual('Invalid field missing for AggregateResult', err);
        err = null;
        try { s.get('missing'); } catch (SObjectException e) { err = e.getMessage(); }
        Assert.areEqual('Invalid field missing for AggregateResult', err);
    }
    @IsTest
    static void populated() {
        // in getPopulatedFieldsAsMap (a comment)
        Account a = new Account(Name = 'Acme');
        insert a;
        SObject r = [SELECT Id, Owner.Name FROM Account LIMIT 1];
        Assert.isTrue(r.getPopulatedFieldsAsMap().containsKey('Owner'));
    }

    @IsTest
    static void addressPicklists() {
        Map<String, Schema.SObjectField> m = ValPlace__c.SObjectType.getDescribe().fields.getMap();
        Schema.DescribeFieldResult country = m.get('spot__countrycode__s').getDescribe();
        Map<String, String> names = new Map<String, String>();
        for (Schema.PicklistEntry e : country.getPicklistValues()) names.put(e.getValue(), e.getLabel());
        Assert.areEqual('United States', names.get('US'));
        Schema.DescribeFieldResult state = m.get('Spot__StateCode__s').getDescribe();
        Assert.isTrue(state.isDependentPicklist());
        Assert.areEqual('Spot__CountryCode__s', state.getController().getDescribe().getName());
        Assert.isTrue(state.getPicklistValues().size() > 0);
    }

    @IsTest
    static void metadataTemplates() {
        Assert.areEqual('On', [SELECT Flag__c FROM Wide8Meta__mdt WHERE DeveloperName = 'Default'].Flag__c);
        Assert.areEqual('On', [SELECT Flag__c FROM Wide8Meta__mdt WHERE DeveloperName = 'Real'].Flag__c);
    }

    @IsTest
    static void settingDefaults() {
        Wide8Cfg__c s = Wide8Cfg__c.getInstance();
        Assert.areEqual(null, s.get('On__c'));
        upsert s;
        Assert.isTrue(Wide8Cfg__c.getInstance().On__c);
    }

    @IsTest
    static void phantomObjects() {
        String path = 'NoSuchWide8__c.Total__c';
        Assert.isNull(Schema.getGlobalDescribe().get(path.substringBefore('.')));
        Assert.isNotNull(Schema.getGlobalDescribe().get('ValPlace__c'));
    }

    @IsTest
    static void setupRecordTypes() {
        Assert.areEqual(0, [SELECT COUNT() FROM RecordType WHERE SobjectType = 'User']);
        Assert.areEqual(0, User.SObjectType.getDescribe().getRecordTypeInfos().size());
    }

    @IsTest
    static void userStamps() {
        User u = [SELECT Id, CreatedDate, LastModifiedDate FROM User WHERE Id = :UserInfo.getUserId()];
        Datetime before = u.LastModifiedDate;
        Assert.isTrue(u.CreatedDate < Datetime.now().addMinutes(-1));
        update u;
        Assert.isTrue([SELECT LastModifiedDate FROM User WHERE Id = :u.Id].LastModifiedDate > before);
    }
}
