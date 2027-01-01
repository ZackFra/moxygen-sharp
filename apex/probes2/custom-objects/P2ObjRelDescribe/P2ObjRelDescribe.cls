@IsTest
private class P2ObjRelDescribe {
    @IsTest
    static void check() {
        Schema.DescribeFieldResult d = Widget__c.Acct__c.getDescribe();
        Assert.areEqual('Acct__r', d.getRelationshipName(), '\'Acct__r\' ;; d.getRelationshipName()');
        Assert.areEqual(Account.SObjectType, d.getReferenceTo()[0], 'Account.SObjectType ;; d.getReferenceTo()[0]');
    }
}
