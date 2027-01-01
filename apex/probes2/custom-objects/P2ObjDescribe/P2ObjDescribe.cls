@IsTest
private class P2ObjDescribe {
    @IsTest
    static void check() {
        Schema.DescribeSObjectResult d = Widget__c.SObjectType.getDescribe();
        Assert.isTrue(d.isCustom(), 'd.isCustom()');
        Assert.areEqual('Widget__c', d.getName(), '\'Widget__c\' ;; d.getName()');
        Assert.areEqual(3, d.getKeyPrefix().length(), '3 ;; d.getKeyPrefix().length()');
        Assert.isTrue(Schema.getGlobalDescribe().containsKey('widget__c'), 'Schema.getGlobalDescribe().containsKey(\'widget__c\')');
    }
}
