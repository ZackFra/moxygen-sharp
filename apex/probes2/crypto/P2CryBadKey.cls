@IsTest
private class P2CryBadKey {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Crypto.generateAesKey(100); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: Crypto.generateAesKey(100);'); }
    }
}
