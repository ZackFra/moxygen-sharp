@IsTest
private class P2CfgHierUser {
    @IsTest
    static void check() {
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'org');
        insert new Hier__c(SetupOwnerId = UserInfo.getUserId(), Val__c = 'usr');
        Assert.areEqual('usr', Hier__c.getInstance().Val__c, '\'usr\' ;; Hier__c.getInstance().Val__c');
        Assert.areEqual('usr', Hier__c.getValues(UserInfo.getUserId()).Val__c, '\'usr\' ;; Hier__c.getValues(UserInfo.getUserId()).Val__c');
        Assert.areEqual('org', Hier__c.getOrgDefaults().Val__c, '\'org\' ;; Hier__c.getOrgDefaults().Val__c');
    }
}
