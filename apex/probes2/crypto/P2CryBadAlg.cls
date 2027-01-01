@IsTest
private class P2CryBadAlg {
    @IsTest
    static void check() {
        { Boolean thrownFlag = false; try { Crypto.generateDigest('NOPE', Blob.valueOf('a')); } catch (Exception caughtEx) { thrownFlag = true; } Assert.isTrue(thrownFlag, 'expected Exception: Crypto.generateDigest(\'NOPE\', Blob.valueOf(\'a\'));'); }
    }
}
