@IsTest
private class P2TrgAddError {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { insert new Account(Name = 'x'); } catch (DmlException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected DmlException: insert new Account(Name = \'x\');'); }
        Assert.areEqual(0, [SELECT COUNT() FROM Account], '0 ;; [SELECT COUNT() FROM Account]');
    }
}
