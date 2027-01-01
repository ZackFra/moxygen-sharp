@IsTest
private class P2SoqlPolyType {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Acme');
        insert a;
        insert new Task(Subject = 's', WhatId = a.Id);
        Assert.areEqual(1, [SELECT COUNT() FROM Task WHERE What.Type = 'Account'], '1 ;; [SELECT COUNT() FROM Task WHERE What.Type = \'Account\']');
        Assert.areEqual('Acme', [SELECT What.Name FROM Task].What.Name, '\'Acme\' ;; [SELECT What.Name FROM Task].What.Name');
    }
}
