@IsTest
private class P2DtBadDate {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Date.valueOf('not a date'); } catch (TypeException ex_) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected TypeException: Date.valueOf(\'not a date\');'); }
    }
}
