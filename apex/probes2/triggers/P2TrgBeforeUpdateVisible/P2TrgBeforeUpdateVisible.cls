@IsTest
private class P2TrgBeforeUpdateVisible {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        insert a;
        a.Name = 'b';
        update a;
        Assert.areEqual('changed', [SELECT Description FROM Account].Description, '\'changed\' ;; [SELECT Description FROM Account].Description');
    }
}
