@IsTest
private class P2SoqlHourInDay {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE HOUR_IN_DAY(CreatedDate) >= 0], '1 ;; [SELECT COUNT() FROM Account WHERE HOUR_IN_DAY(CreatedDate) >= 0]');
    }
}
