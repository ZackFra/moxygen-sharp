@IsTest
private class CoverageCollectionBindTest {
    @IsTest
    static void collectionBinds() {
        insert new List<CoveragePrefix__c>{ new CoveragePrefix__c(Name = 'alpha'), new CoveragePrefix__c(Name = 'beta') };
        List<String> patterns = new List<String>{ '%lph%', 'gam%' };
        Assert.areEqual(1, [SELECT Id FROM CoveragePrefix__c WHERE Name LIKE :patterns].size());
        Set<String> names = new Set<String>{ 'beta', 'gamma' };
        Assert.areEqual(1, [SELECT Id FROM CoveragePrefix__c WHERE Name = :names].size());
        Assert.areEqual(1, [SELECT Id FROM CoveragePrefix__c WHERE Name != :names].size());
        Set<Id> none = new Set<Id>();
        Assert.areEqual(2, [SELECT Id FROM CoveragePrefix__c WHERE Id != :none].size());
        Assert.areEqual(0, [SELECT Id FROM CoveragePrefix__c WHERE Id = :none].size());
    }

    @IsTest
    static void triggerOperationOutsideTrigger() {
        Assert.isNull(Trigger.operationType);
        TriggerOperation op = TriggerOperation.AFTER_INSERT;
        if (Trigger.operationType != null) op = Trigger.operationType;
        Assert.areEqual(TriggerOperation.AFTER_INSERT, op);
        String seen = 'none';
        switch on Trigger.operationType {
            when BEFORE_INSERT { seen = 'insert'; }
            when else { seen = 'else'; }
        }
        Assert.areEqual('else', seen);
    }

    @IsTest
    static void idCastToString() {
        CoveragePrefix__c row = new CoveragePrefix__c(Name = 'a');
        insert row;
        SObject rec = row;
        String id = (String) rec.get('Id');
        Assert.areEqual(String.valueOf(row.Id), id);
        List<Object> values = new List<Object>{ row.Id };
        Assert.areEqual(id, (String) values[0]);
        Assert.areEqual(id, (String) (values.get(0)));
    }

    @IsTest
    static void safeNavigationThroughMissingParent() {
        CoverageNode__c node = new CoverageNode__c();
        Assert.isNull(node?.Up__r.Id);
        Assert.isNull(node?.Up__r.Key__c);
        Assert.isNull(node?.Up__r.Up__r.Key__c);
        node.Up__r = new CoverageNode__c(Key__c = 'k');
        Assert.areEqual('k', node?.Up__r.Key__c);
        Contact c = new Contact();
        Assert.isNull(c?.Account.Name);
        Assert.isNull(c?.Account.Id);
        c = null;
        Assert.isNull(c?.Account.Name);
        node = null;
        Assert.isNull(node?.Up__r.Id);
    }

    @IsTest
    static void metadataCheckboxAndStringKeyedMap() {
        CoverageMeta__mdt meta = new CoverageMeta__mdt();
        Assert.areEqual(false, meta.Enabled__c);
        Assert.areEqual(false, meta.get('Enabled__c'));
        Assert.isFalse(meta.isSet('Enabled__c'));
        Assert.isNull(meta.Flag__c);
        meta.Enabled__c = true;
        Assert.isTrue(meta.Enabled__c);

        CoveragePrefix__c row = new CoveragePrefix__c(Name = 'a');
        insert row;
        Map<String, SObject> byId = new Map<String, SObject>();
        byId.putAll(new List<CoveragePrefix__c>{ row });
        Assert.isTrue(byId.containsKey(row.Id));
    }

    @IsTest
    static void timeLiteralsAndConditionalValueOf() {
        insert new CoveragePrefix__c(Name = 'a', At__c = Time.newInstance(11, 11, 11, 11));
        Assert.areEqual(1, Database.query('SELECT Id FROM CoveragePrefix__c WHERE (At__c = 11:11:11.011Z)').size());
        Assert.areEqual(0, Database.query('SELECT Id FROM CoveragePrefix__c WHERE (At__c != 11:11:11.011Z)').size());
        Assert.areEqual(1, Database.query('SELECT Id FROM CoveragePrefix__c WHERE At__c IN (11:11:11.011Z,12:00:00.000Z)').size());
        Object missing = null;
        Boolean pick = missing == null;
        Assert.isNull(String.valueOf(pick ? missing : 'x'));
        Assert.areEqual('x', String.valueOf(!pick ? missing : 'x'));
    }

    @IsTest
    static void stringEqualsBoxedId() {
        SObject rec = new Contact(AccountId = '001000000000001AAA');
        String text = '001000000000001AAA';
        Assert.isTrue(text == rec.get('AccountId'));
        Assert.isTrue(rec.get('AccountId') == text);
        Assert.isFalse(text != rec.get('AccountId'));
        Assert.isFalse('abc' == rec.get('AccountId'));
    }

    @IsTest
    static void aggregateAliasKeepsCase() {
        insert new CoveragePrefix__c(Name = 'a');
        List<AggregateResult> rows = (List<AggregateResult>) Database.queryWithBinds('SELECT MAX(Name) name FROM CoveragePrefix__c', new Map<String, Object>(), AccessLevel.SYSTEM_MODE);
        Map<String, Object> copy = new Map<String, Object>();
        copy.putAll(rows[0].getPopulatedFieldsAsMap());
        Assert.areEqual('a', copy.get('name'));
    }
}
