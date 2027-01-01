@IsTest
private class P2ObjStdField {
    @IsTest
    static void check() {
        upsert new Account(Name = 'a', Ext__c = 'E', Score__c = 3) Ext__c;
        upsert new Account(Name = 'b', Ext__c = 'E') Ext__c;
        Account r = [SELECT Name, Score__c FROM Account];
        Assert.areEqual('b', r.Name, '\'b\' ;; r.Name');
        Assert.areEqual(3, r.Score__c, '3 ;; r.Score__c');
    }
}
