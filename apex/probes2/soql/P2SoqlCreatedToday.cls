@IsTest
private class P2SoqlCreatedToday {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE CreatedDate = TODAY], '1 ;; [SELECT COUNT() FROM Account WHERE CreatedDate = TODAY]');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE CreatedDate = THIS_YEAR], '1 ;; [SELECT COUNT() FROM Account WHERE CreatedDate = THIS_YEAR]');
    }
}
