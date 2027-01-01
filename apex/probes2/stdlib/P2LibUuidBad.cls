@IsTest
private class P2LibUuidBad {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { UUID.fromString('nope'); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: UUID.fromString(\'nope\');'); }
    }
}
