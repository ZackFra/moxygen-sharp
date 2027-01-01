@IsTest
private class P2SoqlTypeofDynamic {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'Acme', NumberOfEmployees = 7);
        insert a;
        insert new Task(Subject = 's', WhatId = a.Id);
        Task t = (Task) Database.query('SELECT TYPEOF What WHEN Account THEN NumberOfEmployees END FROM Task')[0];
        Assert.areEqual(7, t.What.get('NumberOfEmployees'), '7 ;; t.What.get(\'NumberOfEmployees\')');
    }
}
