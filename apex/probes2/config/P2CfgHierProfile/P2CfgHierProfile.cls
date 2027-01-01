@IsTest
private class P2CfgHierProfile {
    @IsTest
    static void check() {
        insert new Hier__c(SetupOwnerId = UserInfo.getOrganizationId(), Val__c = 'org');
        insert new Hier__c(SetupOwnerId = UserInfo.getProfileId(), Val__c = 'prof');
        Assert.areEqual('prof', Hier__c.getInstance(UserInfo.getUserId()).Val__c, '\'prof\' ;; Hier__c.getInstance(UserInfo.getUserId()).Val__c');
    }
}
