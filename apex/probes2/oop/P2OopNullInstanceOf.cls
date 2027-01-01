@IsTest
private class P2OopNullInstanceOf {
    @IsTest
    static void check() {
        Object o = null;
        Assert.isFalse(o instanceof String, 'o instanceof String');
    }
}
