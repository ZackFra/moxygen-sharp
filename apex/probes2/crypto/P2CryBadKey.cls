@IsTest
private class P2CryBadKey {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Crypto.generateAesKey(100); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: Crypto.generateAesKey(100);'); }
    }
}
