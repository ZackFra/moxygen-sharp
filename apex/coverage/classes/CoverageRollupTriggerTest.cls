@IsTest
private class CoverageRollupTriggerTest {
    private static CoverageRollup__c parent() {
        CoverageRollup__c parent = new CoverageRollup__c(Name = 'P');
        insert parent;
        CoverageRollupTriggerLog.enabled = true;
        return parent;
    }

    private static String events() {
        String joined = String.join(CoverageRollupTriggerLog.events, ', ');
        CoverageRollupTriggerLog.events.clear();
        return joined;
    }

    @IsTest
    static void changedSummariesFireParentUpdateTriggers() {
        CoverageRollup__c parent = parent();
        CoverageRollupLine__c line = new CoverageRollupLine__c(Name = 'A', Parent__c = parent.Id, Amount__c = 10);
        insert new List<CoverageRollupLine__c>{ line, new CoverageRollupLine__c(Name = 'B', Parent__c = parent.Id, Amount__c = 5) };
        Assert.areEqual('before 0>2 0>15, after 0>2 0>15', events());
        Assert.areEqual('Rolled 2', [SELECT Name FROM CoverageRollup__c WHERE Id = :parent.Id].Name);

        update new CoverageRollupLine__c(Id = line.Id, Amount__c = 20);
        Assert.areEqual('before 2>2 15>25, after 2>2 15>25', events());

        update new CoverageRollupLine__c(Id = line.Id, Name = 'Renamed');
        Assert.areEqual('', events());

        upsert new CoverageRollupLine__c(Id = line.Id, Amount__c = 30);
        Assert.areEqual('before 2>2 25>35, after 2>2 25>35', events());

        delete line;
        Assert.areEqual('before 2>1 35>5, after 2>1 35>5', events());

        undelete line;
        Assert.areEqual('before 1>2 5>35, after 1>2 5>35', events());
    }

    @IsTest
    static void dataWeaveRegexMatching() {
        String json = DataWeave.Script.createScript('rcMatch').execute(new Map<String, Object>{ 'payload' => '[{"kind":"ns.Thing","data":{"a":"2024-01-02","b":"2024-99-99","c":"x"}},{"kind":"other"}]' }).getValueAsString();
        Assert.isTrue(json.contains('"ns.Thing"'), json);
        Assert.isTrue(json.contains('"2024-01-02"'), json);
        Assert.isTrue(json.contains('"bad"'), json);
        Assert.isTrue(json.contains('"x!"'), json);
        Assert.isTrue(json.contains('"other"'), json);
    }

    @IsTest
    static void safeNavigationThroughMissingParent() {
        CoverageRollupLine__c line = new CoverageRollupLine__c();
        Assert.isNull(line?.Parent__r.Id);
        Assert.isNull(line?.Parent__r.LineCount__c);
        Contact person = new Contact();
        Assert.isNull(person?.Account.Name);
    }

    @IsTest
    static void stringKeyedMapsAcceptRecords() {
        Account acc = new Account(Name = 'Keyed');
        insert acc;
        Map<String, SObject> byKey = new Map<String, SObject>();
        byKey.putAll(new List<SObject>{ acc });
        Assert.isTrue(byKey.containsKey(String.valueOf(acc.Id)));
    }

    @IsTest
    static void recordHashCodesFollowContent() {
        Object a = new Account(Name = 'One', AnnualRevenue = 5);
        Object b = new Account(AnnualRevenue = 5.0, Name = 'One');
        Object c = new Account(Name = 'Two', AnnualRevenue = 5);
        Assert.areEqual(a.hashCode(), b.hashCode());
        Assert.areNotEqual(a.hashCode(), c.hashCode());
    }

    @IsTest
    static void parentErrorsFailTheChildSave() {
        CoverageRollup__c parent = parent();
        CoverageRollupTriggerLog.reject = true;
        Database.SaveResult result = Database.insert(new CoverageRollupLine__c(Name = 'A', Parent__c = parent.Id), false);
        Assert.isFalse(result.isSuccess());
        Assert.areEqual('Rejected by parent', result.getErrors()[0].getMessage());
        Assert.areEqual(0, [SELECT COUNT() FROM CoverageRollupLine__c]);
    }
}
