@IsTest
private class P2CfgHierValues {
    @IsTest
    static void check() {
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'org');
        Assert.isNull(Hier__c.getValues(UserInfo.getUserId()), 'Hier__c.getValues(UserInfo.getUserId())');
        Assert.areEqual('org', Hier__c.getValues(UserInfo.getOrganizationId()).Val__c, '\'org\' ;; Hier__c.getValues(UserInfo.getOrganizationId()).Val__c');
    }
}
