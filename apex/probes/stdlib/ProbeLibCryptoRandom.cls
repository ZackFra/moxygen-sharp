@IsTest
private class ProbeLibCryptoRandom {
    @IsTest
    static void check() {
        Assert.isNotNull(Crypto.getRandomInteger(), 'isNotNull(Crypto.getRandomInteger())');
        Assert.isNotNull(Crypto.getRandomLong(), 'isNotNull(Crypto.getRandomLong())');
    }
}
