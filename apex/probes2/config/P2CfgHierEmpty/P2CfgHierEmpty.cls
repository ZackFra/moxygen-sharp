@IsTest
private class P2CfgHierEmpty {
    @IsTest
    static void check() {
        Hier__c h = Hier__c.getOrgDefaults();
        Assert.isNotNull(h, 'h');
        Assert.isNull(h.Id, 'h.Id');
        Assert.isNull(h.Val__c, 'h.Val__c');
        Assert.isFalse(h.On__c, 'h.On__c');
    }
}
