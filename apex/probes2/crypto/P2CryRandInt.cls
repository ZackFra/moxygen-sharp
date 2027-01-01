@IsTest
private class P2CryRandInt {
    @IsTest
    static void check() {
        Integer a = Crypto.getRandomInteger();
        Assert.isNotNull(a, 'a');
    }
}
