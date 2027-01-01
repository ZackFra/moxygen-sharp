@IsTest
private class P2DtBadDate {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Date.valueOf('not a date'); } catch (TypeException ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected TypeException: Date.valueOf(\'not a date\');'); }
    }
}
