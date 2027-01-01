@IsTest
private class P2TrgGenericHandler {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual('gen', [SELECT Description FROM Account].Description, '\'gen\' ;; [SELECT Description FROM Account].Description');
    }
}
