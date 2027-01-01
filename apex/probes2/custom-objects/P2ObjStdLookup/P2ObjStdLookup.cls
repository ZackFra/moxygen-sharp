@IsTest
private class P2ObjStdLookup {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        insert a;
        insert new Contact(LastName = 'c', Other__c = a.Id);
        Assert.areEqual('a', [SELECT Other__r.Name FROM Contact].Other__r.Name, '\'a\' ;; [SELECT Other__r.Name FROM Contact].Other__r.Name');
        Assert.areEqual(1, [SELECT (SELECT Id FROM Others__r) FROM Account].Others__r.size(), '1 ;; [SELECT (SELECT Id FROM Others__r) FROM Account].Others__r.size()');
    }
}
