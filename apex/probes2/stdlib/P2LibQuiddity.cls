@IsTest
private class P2LibQuiddity {
    @IsTest
    static void check() {
        Quiddity q = Request.getCurrent().getQuiddity();
        Assert.isTrue(q == Quiddity.RUNTEST_SYNC || q == Quiddity.RUNTEST_DEPLOY, 'test quiddity: ' + q);
    }
}
