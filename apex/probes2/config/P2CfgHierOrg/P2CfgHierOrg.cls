@IsTest
private class P2CfgHierOrg {
    @IsTest
    static void check() {
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'org');
        Assert.areEqual('org', Hier__c.getOrgDefaults().Val__c, '\'org\' ;; Hier__c.getOrgDefaults().Val__c');
        Assert.areEqual('org', Hier__c.getInstance().Val__c, '\'org\' ;; Hier__c.getInstance().Val__c');
    }
}
