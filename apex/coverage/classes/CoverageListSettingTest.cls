@IsTest
private class CoverageListSettingTest {
    @IsTest
    static void accessorsReturnNamedRows() {
        CoverageListSetting__c north = new CoverageListSetting__c();
        north.Name = 'North';
        north.Value__c = 'Alpha';
        insert north;

        CoverageListSetting__c south = new CoverageListSetting__c();
        south.Name = 'South';
        south.Value__c = 'Beta';
        insert south;

        CoverageListSetting__c byInstance = CoverageListSetting__c.getInstance('North');
        CoverageListSetting__c byValues = CoverageListSetting__c.getValues('North');
        Assert.areEqual('Alpha', byInstance.Value__c, 'getInstance returns the named list row');
        Assert.areEqual('Alpha', byValues.Value__c, 'getValues returns the named list row');
        Assert.areEqual(byInstance.Id, byValues.Id, 'getInstance and getValues return the same named row');
        Assert.areEqual('Beta', CoverageListSetting__c.getInstance('South').Value__c, 'second named list row');

        Map<String, CoverageListSetting__c> all = CoverageListSetting__c.getAll();
        Assert.areEqual(2, all.size(), 'getAll returns every list row');
        Assert.areEqual('Alpha', all.get('North').Value__c, 'getAll is keyed by Name');
        Assert.areEqual('Beta', all.get('South').Value__c, 'getAll keeps each named row');
        Assert.areEqual(null, CoverageListSetting__c.getInstance('Missing'), 'missing list getInstance is null');
        Assert.areEqual(null, CoverageListSetting__c.getValues('Missing'), 'missing list getValues is null');
    }

    @IsTest
    static void listRowsAreNotMergedAcrossNames() {
        CoverageListSetting__c north = new CoverageListSetting__c();
        north.Name = 'North';
        north.Value__c = 'Alpha';
        insert north;

        CoverageListSetting__c other = CoverageListSetting__c.getValues('South');
        Assert.areEqual(null, other, 'a missing list name does not borrow another row');
        Assert.areEqual('Alpha', CoverageListSetting__c.getInstance('North').Value__c, 'named list row stays independent');
    }
}
