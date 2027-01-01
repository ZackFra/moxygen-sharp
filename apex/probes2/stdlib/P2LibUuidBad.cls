@IsTest
private class P2LibUuidBad {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { UUID.fromString('nope'); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: UUID.fromString(\'nope\');'); }
    }
}
