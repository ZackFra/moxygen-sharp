@IsTest
private class ProbeDtFormatGmt {
    @IsTest
    static void check() {
        Datetime dt = Datetime.newInstanceGmt(2024, 6, 5, 13, 45, 30);
        Assert.areEqual('2024-06-05 13:45:30', dt.formatGmt('yyyy-MM-dd HH:mm:ss'), 'areEqual(\'2024-06-05 13:45:30\', dt.formatGmt(\'yyyy-MM-dd HH:mm:ss\'))');
    }
}
