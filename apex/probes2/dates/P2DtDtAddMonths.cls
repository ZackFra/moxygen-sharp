@IsTest
private class P2DtDtAddMonths {
    @IsTest
    static void check() {
        Assert.areEqual(Datetime.newInstanceGmt(2024, 2, 29, 12, 0, 0), Datetime.newInstanceGmt(2024, 1, 31, 12, 0, 0).addMonths(1), 'Datetime.newInstanceGmt(2024, 2, 29, 12, 0, 0) ;; Datetime.newInstanceGmt(2024, 1, 31, 12, 0, 0).addMonths(1)');
    }
}
