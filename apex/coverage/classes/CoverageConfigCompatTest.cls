@IsTest
private class CoverageConfigCompatTest {
    @IsTest
    static void metadataAccessors() {
        Map<String, CoverageMeta__mdt> all = CoverageMeta__mdt.getAll();
        Assert.isTrue(all.containsKey('Default'), 'getAll is keyed by DeveloperName');
        Assert.areEqual('On', all.get('Default').Flag__c, 'getAll loads fields');
        CoverageMeta__mdt row = CoverageMeta__mdt.getInstance('Default');
        Assert.areEqual('On', row.Flag__c, 'by name');
        Assert.areEqual('Default', CoverageMeta__mdt.getInstance(row.Id).DeveloperName, 'by id');
        Assert.isNull(CoverageMeta__mdt.getInstance('Missing'), 'missing row');
        Assert.areEqual(0, Limits.getQueries(), 'accessors are free');
    }

    @IsTest
    static void metadataQueriesAreFree() {
        List<CoverageMeta__mdt> rows = [SELECT Flag__c FROM CoverageMeta__mdt];
        Integer n = [SELECT COUNT() FROM CoverageMeta__mdt];
        Assert.areEqual(n, rows.size(), 'same rows');
        Assert.areEqual(0, Limits.getQueries(), 'custom metadata queries are exempt');
        List<Account> accounts = [SELECT Id FROM Account];
        Assert.areEqual(1, Limits.getQueries(), 'other queries count');
    }

    @IsTest
    static void settingsAccessors() {
        CoverageSetting__c empty = CoverageSetting__c.getOrgDefaults();
        Assert.areEqual(null, empty.get('Enabled__c'), 'checkbox is null without rows');
        insert new CoverageListSetting__c(Name = 'Key', Value__c = 'v');
        Assert.areEqual('v', CoverageListSetting__c.getValues('Key').Value__c, 'exact name');
        Assert.isNull(CoverageListSetting__c.getValues('KEY'), 'names are case-sensitive');
        Assert.areEqual(1, CoverageListSetting__c.getAll().size(), 'one row');
        Assert.areEqual(0, Limits.getQueries(), 'settings accessors are free');
    }

    @IsTest
    static void duplicateListSettings() {
        List<Database.SaveResult> results = Database.insert(new List<CoverageListSetting__c>{
            new CoverageListSetting__c(Name = 'k'), new CoverageListSetting__c(Name = 'k')}, false);
        Assert.isTrue(results[0].isSuccess(), 'first row');
        Assert.isFalse(results[1].isSuccess(), 'duplicate in one statement');
        Assert.areEqual('FIELD_INTEGRITY_EXCEPTION', results[1].getErrors()[0].getStatusCode(), 'status');
        insert new CoverageListSetting__c(Name = 'k');
        Boolean failed = false;
        try {
            CoverageListSetting__c.getAll();
        } catch (ListException caught) {
            failed = caught.getMessage().contains('duplicate Name');
        }
        Assert.isTrue(failed, 'getAll rejects duplicates');
    }

    @IsTest
    static void numericDescribeTypes() {
        Assert.areEqual(Schema.DisplayType.CURRENCY, CoverageConfigItem__c.Cost__c.getDescribe().getType(), 'currency');
        Assert.areEqual(Schema.DisplayType.PERCENT, CoverageConfigItem__c.Share__c.getDescribe().getType(), 'percent');
        Assert.areEqual(Schema.DisplayType.DOUBLE, CoverageConfigItem__c.Qty__c.getDescribe().getType(), 'number');
    }

    @IsTest
    static void multiSelectFilters() {
        insert new List<CoverageConfigItem__c>{
            new CoverageConfigItem__c(Name = 'a', Tags__c = 'Red;Blue'),
            new CoverageConfigItem__c(Name = 'b', Tags__c = 'Green')};
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageConfigItem__c WHERE Tags__c INCLUDES ('Blue')], 'last value');
        Assert.areEqual(2, [SELECT COUNT() FROM CoverageConfigItem__c WHERE Tags__c INCLUDES ('Blue', 'Green')], 'any option');
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageConfigItem__c WHERE Tags__c INCLUDES ('Blue;Red')], 'all values');
        Assert.areEqual(0, [SELECT COUNT() FROM CoverageConfigItem__c WHERE Tags__c INCLUDES ('Red;Green')], 'partial option');
        Assert.areEqual(1, [SELECT COUNT() FROM CoverageConfigItem__c WHERE Tags__c EXCLUDES ('Blue')], 'excludes');
    }

    @IsTest
    static void picklistOrder() {
        insert new List<CoverageConfigItem__c>{
            new CoverageConfigItem__c(Name = 'a', Phase__c = 'Alpha'),
            new CoverageConfigItem__c(Name = 'z', Phase__c = 'Zeta'),
            new CoverageConfigItem__c(Name = 'm', Phase__c = 'Mid')};
        Assert.areEqual('z', [SELECT Name FROM CoverageConfigItem__c ORDER BY Phase__c LIMIT 1].Name, 'defined order');
        Assert.areEqual('m', [SELECT Name FROM CoverageConfigItem__c ORDER BY Phase__c DESC LIMIT 1].Name, 'descending');
    }

    @IsTest
    static void recalculateFormulas() {
        CoverageConfigItem__c item = new CoverageConfigItem__c(Name = 'w', Qty__c = 4);
        List<FormulaRecalcResult> results = Formula.recalculateFormulas(new List<CoverageConfigItem__c>{item});
        Assert.isTrue(results[0].isSuccess(), 'success');
        Assert.areEqual(0, results[0].getErrors().size(), 'no errors');
        Assert.areEqual(8, item.Twice__c, 'in memory');
        insert item;
        CoverageConfigItem__c partial = new CoverageConfigItem__c(Id = item.Id, Qty__c = 5);
        Formula.recalculateFormulas(new List<CoverageConfigItem__c>{partial});
        Assert.areEqual(10, partial.Twice__c, 'in-memory value wins');
    }

    @IsTest
    static void upsertExpressions() {
        upsert new CoverageConfigItem__c(Name = 'a', Key__c = 'K', Qty__c = 3) Key__c;
        upsert new CoverageConfigItem__c(Name = 'b', Key__c = 'K') CoverageConfigItem__c.Key__c;
        upsert new List<CoverageConfigItem__c>{new CoverageConfigItem__c(Name = 'c', Key__c = 'K')} Key__c;
        CoverageConfigItem__c row = [SELECT Name, Qty__c, On__c FROM CoverageConfigItem__c];
        Assert.areEqual('c', row.Name, 'updated');
        Assert.areEqual(3, row.Qty__c, 'omitted field kept');
        Assert.isFalse(row.On__c, 'checkbox assertion');
    }

    @IsTest
    static void childRelationshipOnAccount() {
        Account acct = new Account(Name = 'acc');
        insert acct;
        insert new CoverageConfigItem__c(Name = 'w', Acct__c = acct.Id);
        Assert.areEqual('w', [SELECT (SELECT Name FROM ConfigItems__r) FROM Account WHERE Id = :acct.Id].ConfigItems__r[0].Name, 'child row');
    }
}
