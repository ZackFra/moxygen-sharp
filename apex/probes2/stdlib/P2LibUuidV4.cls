@IsTest
private class P2LibUuidV4 {
    @IsTest
    static void check() {
        String s = UUID.randomUUID().toString();
        Assert.isTrue(Pattern.matches('[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}', s), 'Pattern.matches(\'[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}\', s)');
        Assert.isFalse(UUID.randomUUID().equals(UUID.randomUUID()), 'UUID.randomUUID().equals(UUID.randomUUID())');
    }
}
