@IsTest
private class P2ObjLookup {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'acc');
        insert a;
        insert new Widget__c(Name = 'w', Acct__c = a.Id);
        Assert.areEqual('acc', [SELECT Acct__r.Name FROM Widget__c].Acct__r.Name, '\'acc\' ;; [SELECT Acct__r.Name FROM Widget__c].Acct__r.Name');
        Assert.areEqual('w', [SELECT (SELECT Name FROM Widgets__r) FROM Account].Widgets__r[0].Name, '\'w\' ;; [SELECT (SELECT Name FROM Widgets__r) FROM Account].Widgets__r[0].Name');
    }
}
