@IsTest
private class P2SoqlTypeofElse {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Acme');
        insert a;
        insert new Task(Subject = 's', WhatId = a.Id);
        Task t = [SELECT TYPEOF What WHEN Opportunity THEN Amount ELSE Name END FROM Task];
        Assert.areEqual('Acme', t.What.get('Name'), '\'Acme\' ;; t.What.get(\'Name\')');
    }
}
