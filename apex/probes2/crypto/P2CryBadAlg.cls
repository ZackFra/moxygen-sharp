@IsTest
private class P2CryBadAlg {
    @IsTest
    static void check() {
        { Boolean thrown_ = false; try { Crypto.generateDigest('NOPE', Blob.valueOf('a')); } catch (Exception ex_) { thrown_ = true; } Assert.isTrue(thrown_, 'expected Exception: Crypto.generateDigest(\'NOPE\', Blob.valueOf(\'a\'));'); }
    }
}
