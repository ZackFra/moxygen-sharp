@IsTest
private class P2CfgIsCustomSetting {
    @IsTest
    static void check() {
        Assert.isTrue(Hier__c.SObjectType.getDescribe().isCustomSetting(), 'Hier__c.SObjectType.getDescribe().isCustomSetting()');
    }
}
