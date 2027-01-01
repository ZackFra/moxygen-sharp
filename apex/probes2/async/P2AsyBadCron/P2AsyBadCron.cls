@IsTest
private class P2AsyBadCron {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { System.schedule('bad', 'nonsense', new S()); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: System.schedule(\'bad\', \'nonsense\', new S());'); }
    }
}
