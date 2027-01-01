@IsTest
private class ProbeLibCryptoRandom {
    @IsTest
    static void check() {
        Assert.isNotNull(Crypto.getRandomInteger());
        Assert.isNotNull(Crypto.getRandomLong());
    }
}
