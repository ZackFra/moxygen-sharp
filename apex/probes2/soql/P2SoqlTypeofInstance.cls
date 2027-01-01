@IsTest
private class P2SoqlTypeofInstance {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Acme');
        insert a;
        insert new Task(Subject = 's', WhatId = a.Id);
        Task t = [SELECT TYPEOF What WHEN Account THEN Phone ELSE Name END FROM Task];
        Assert.isTrue(t.What instanceof Account, 't.What instanceof Account');
    }
}
