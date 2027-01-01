@IsTest
private class P2SoqlDateTimeConst {
    @IsTest
    static void check() {
        insert new Account(Name = 'x');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE CreatedDate > 2000-01-01T00:00:00Z], '1 ;; [SELECT COUNT() FROM Account WHERE CreatedDate > 2000-01-01T00:00:00Z]');
        Assert.areEqual(1, [SELECT COUNT() FROM Account WHERE CreatedDate < 2100-01-01T00:00:00+01:00], '1 ;; [SELECT COUNT() FROM Account WHERE CreatedDate < 2100-01-01T00:00:00+01:00]');
    }
}
