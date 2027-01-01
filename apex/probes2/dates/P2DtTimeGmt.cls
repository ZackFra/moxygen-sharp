@IsTest
private class P2DtTimeGmt {
    @IsTest
    static void check() {
        Assert.areEqual(Time.newInstance(4, 5, 6, 0), Datetime.newInstanceGmt(2024, 1, 1, 4, 5, 6).timeGmt(), 'Time.newInstance(4, 5, 6, 0) ;; Datetime.newInstanceGmt(2024, 1, 1, 4, 5, 6).timeGmt()');
    }
}
