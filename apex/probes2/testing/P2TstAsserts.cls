@IsTest
private class P2TstAsserts {
    @IsTest
    static void check() {
        Object o = new List<String>();
        Assert.isInstanceOfType(o, List<String>.class);
        Assert.isNotInstanceOfType(o, String.class);
        Assert.areNotEqual(1, 2, 'm');
        System.assertNotEquals(1, 2);
        System.assert(true, 'm');
    }
}
