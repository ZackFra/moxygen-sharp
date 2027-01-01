@IsTest
private class P2TstSetup {
    @IsTest
    static void check() {
        Assert.areEqual(1, [SELECT COUNT() FROM Account], '1 ;; [SELECT COUNT() FROM Account]');
    }

    @TestSetup static void setup() { insert new Account(Name = 's'); }
}
