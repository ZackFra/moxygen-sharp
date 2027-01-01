@IsTest
private class P2LibRequest {
    @IsTest
    static void check() {
        Request r = Request.getCurrent();
        Assert.isNotNull(r.getRequestId(), 'r.getRequestId()');
        Assert.areEqual(r.getRequestId(), Request.getCurrent().getRequestId(), 'r.getRequestId() ;; Request.getCurrent().getRequestId()');
        Assert.isNotNull(r.getQuiddity(), 'r.getQuiddity()');
    }
}
