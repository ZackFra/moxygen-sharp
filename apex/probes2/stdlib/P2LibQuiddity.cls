@IsTest
private class P2LibQuiddity {
    @IsTest
    static void check() {
        Assert.areEqual(Quiddity.RUNTEST_SYNC, Request.getCurrent().getQuiddity(), 'Quiddity.RUNTEST_SYNC ;; Request.getCurrent().getQuiddity()');
    }
}
