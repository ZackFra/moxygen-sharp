@IsTest
private class P2TrgHandler {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual('handled', [SELECT Description FROM Account].Description, '\'handled\' ;; [SELECT Description FROM Account].Description');
    }
}
