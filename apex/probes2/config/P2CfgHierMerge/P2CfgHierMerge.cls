@IsTest
private class P2CfgHierMerge {
    @IsTest
    static void check() {
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'org');
        insert new Hier__c(SetupOwnerId = UserInfo.getUserId(), On__c = true);
        Hier__c h = Hier__c.getInstance();
        Assert.areEqual('org', h.Val__c, '\'org\' ;; h.Val__c');
        Assert.isTrue(h.On__c, 'h.On__c');
    }
}
