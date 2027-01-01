@IsTest
private class P2TrgAddErrorDelete {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        { Boolean thrown_ = false; try { delete a; } catch (DmlException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected DmlException: delete a;'); }
        Assert.areEqual(1, [SELECT COUNT() FROM Account], '1 ;; [SELECT COUNT() FROM Account]');
    }
}
