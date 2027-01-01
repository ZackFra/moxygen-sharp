@IsTest
private class P2AsyBadCron {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { System.schedule('bad', 'nonsense', new S()); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: System.schedule(\'bad\', \'nonsense\', new S());'); }
    }
}
