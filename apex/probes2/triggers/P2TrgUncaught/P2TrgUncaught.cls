@IsTest
private class P2TrgUncaught {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { insert new Account(Name = 'x'); } catch (DmlException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected DmlException: insert new Account(Name = \'x\');'); }
    }
}
