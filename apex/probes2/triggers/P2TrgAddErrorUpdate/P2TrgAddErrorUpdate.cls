@IsTest
private class P2TrgAddErrorUpdate {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        a.Name = 'y';
        { Boolean thrown_ = false; try { update a; } catch (DmlException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected DmlException: update a;'); }
        Assert.areEqual('x', [SELECT Name FROM Account].Name, '\'x\' ;; [SELECT Name FROM Account].Name');
    }
}
