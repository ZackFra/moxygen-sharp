@IsTest
private class P2SoqlTypeof {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Acme', NumberOfEmployees = 7);
        insert a;
        insert new Task(Subject = 's', WhatId = a.Id);
        Task t = [SELECT TYPEOF What WHEN Account THEN NumberOfEmployees WHEN Opportunity THEN Amount ELSE Name END FROM Task];
        Assert.areEqual(7, ((Account) t.What).NumberOfEmployees, '7 ;; ((Account) t.What).NumberOfEmployees');
    }
}
