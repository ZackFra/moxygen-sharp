@IsTest
private class P2ObjLookupSetNull {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'acc');
        insert a;
        insert new Widget__c(Name = 'w', Acct__c = a.Id);
        delete a;
        Assert.isNull([SELECT Acct__c FROM Widget__c].Acct__c, '[SELECT Acct__c FROM Widget__c].Acct__c');
    }
}
