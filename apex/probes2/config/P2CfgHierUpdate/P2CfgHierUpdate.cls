@IsTest
private class P2CfgHierUpdate {
    @IsTest
    static void check() {
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'a');
        Hier__c h = Hier__c.getOrgDefaults();
        h.Val__c = 'b';
        update h;
        Assert.areEqual('b', Hier__c.getOrgDefaults().Val__c, '\'b\' ;; Hier__c.getOrgDefaults().Val__c');
    }
}
