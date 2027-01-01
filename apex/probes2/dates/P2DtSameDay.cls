@IsTest
private class P2DtSameDay {
    @IsTest
    static void check() {
        Assert.isTrue(Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 0).isSameDay(Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 1)), 'Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 0).isSameDay(Datetime.newInstanceGmt(2024, 1, 1, 0, 0, 1))');
    }
}
