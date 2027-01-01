@IsTest
private class P2TrgBeforeInsert {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'a');
        insert a;
        Assert.areEqual('set', [SELECT Description FROM Account WHERE Id = :a.Id].Description, '\'set\' ;; [SELECT Description FROM Account WHERE Id = :a.Id].Description');
    }
}
