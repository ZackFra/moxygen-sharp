@IsTest
private class P2CryRandLong {
    @IsTest
    static void check() {
        Long a = Crypto.getRandomLong();
        Long b = Crypto.getRandomLong();
        Assert.areNotEqual(a, b, 'a ;; b');
    }
}
