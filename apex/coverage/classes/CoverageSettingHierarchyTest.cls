@IsTest
private class CoverageSettingHierarchyTest {
    @IsTest
    static void getInstanceMergesUserProfileAndOrgFields() {
        CoverageSetting__c orgSetting = new CoverageSetting__c();
        orgSetting.Name = 'Org';
        orgSetting.SetupOwnerId = UserInfo.getOrganizationId();
        orgSetting.Flag__c = 'Hello';
        orgSetting.Status__c = 'World';
        insert orgSetting;

        CoverageSetting__c profileSetting = new CoverageSetting__c();
        profileSetting.Name = 'Profile';
        profileSetting.SetupOwnerId = UserInfo.getProfileId();
        profileSetting.Flag__c = 'Goodbye';
        insert profileSetting;

        CoverageSetting__c userSetting = new CoverageSetting__c();
        userSetting.Name = 'User';
        userSetting.SetupOwnerId = UserInfo.getUserId();
        userSetting.Flag__c = 'Fluffy';
        insert userSetting;

        CoverageSetting__c merged = CoverageSetting__c.getInstance();
        Assert.areEqual('Fluffy', merged.Flag__c, 'user field wins');
        Assert.areEqual('World', merged.Status__c, 'org field fills blank user field');
        Assert.areEqual(UserInfo.getUserId(), merged.SetupOwnerId, 'merged owner is the current user');

        CoverageSetting__c profileMerged = CoverageSetting__c.getInstance(UserInfo.getProfileId());
        Assert.areEqual('Goodbye', profileMerged.Flag__c, 'profile field wins over org');
        Assert.areEqual('World', profileMerged.Status__c, 'profile merge keeps org field');

        CoverageSetting__c orgDefaults = CoverageSetting__c.getOrgDefaults();
        Assert.areEqual('Hello', orgDefaults.Flag__c, 'org default flag');
        Assert.areEqual('World', orgDefaults.Status__c, 'org default status');

        CoverageSetting__c userOnly = CoverageSetting__c.getValues(UserInfo.getUserId());
        Assert.areEqual('Fluffy', userOnly.Flag__c, 'user values flag');
        Assert.areEqual(null, userOnly.Status__c, 'user values do not merge org fields');

        CoverageSetting__c profileOnly = CoverageSetting__c.getValues(UserInfo.getProfileId());
        Assert.areEqual('Goodbye', profileOnly.Flag__c, 'profile values flag');
        Assert.areEqual(null, profileOnly.Status__c, 'profile values do not merge org fields');
    }

    @IsTest
    static void ownerlessRowIsTheOrgDefault() {
        upsert new CoverageSetting__c(Enabled__c = true);
        Assert.isTrue(CoverageSetting__c.getInstance().Enabled__c);
        Assert.isTrue(CoverageSetting__c.getOrgDefaults().Enabled__c);
    }

    @IsTest
    static void missingHierarchyRowsReturnMergedDefaults() {
        CoverageSetting__c orgSetting = new CoverageSetting__c();
        orgSetting.Name = 'Org';
        orgSetting.Flag__c = 'Hello';
        orgSetting.Status__c = 'World';
        insert orgSetting;

        CoverageSetting__c merged = CoverageSetting__c.getInstance();
        Assert.areEqual(null, merged.Id, 'missing user row has no id');
        Assert.areEqual('Hello', merged.Flag__c, 'org flag is used when user and profile rows are missing');
        Assert.areEqual('World', merged.Status__c, 'org status is used when user and profile rows are missing');
        Assert.areEqual(UserInfo.getUserId(), merged.SetupOwnerId, 'missing user row still names the current user');
        Assert.areEqual(null, CoverageSetting__c.getValues(UserInfo.getUserId()), 'missing user values are null');
    }
}
