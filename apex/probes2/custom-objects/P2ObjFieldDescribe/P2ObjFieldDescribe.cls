@IsTest
private class P2ObjFieldDescribe {
    @IsTest
    static void check() {
        Schema.DescribeFieldResult d = Widget__c.Code__c.getDescribe();
        Assert.areEqual(20, d.getLength(), '20 ;; d.getLength()');
        Assert.isTrue(d.isExternalId(), 'd.isExternalId()');
        Assert.isTrue(d.isUnique(), 'd.isUnique()');
        Assert.isTrue(d.isCustom(), 'd.isCustom()');
        Assert.areEqual(Schema.DisplayType.CURRENCY, Widget__c.Price__c.getDescribe().getType(), 'Schema.DisplayType.CURRENCY ;; Widget__c.Price__c.getDescribe().getType()');
    }
}
