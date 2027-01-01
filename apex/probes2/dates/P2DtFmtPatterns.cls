@IsTest
private class P2DtFmtPatterns {
    @IsTest
    static void check() {
        Datetime d = Datetime.newInstanceGmt(2024, 3, 5, 15, 4, 9);
        Assert.areEqual('Tue, 05 Mar 2024 03:04:09 PM', d.formatGmt('EEE, dd MMM yyyy hh:mm:ss a'), '\'Tue, 05 Mar 2024 03:04:09 PM\' ;; d.formatGmt(\'EEE, dd MMM yyyy hh:mm:ss a\')');
        Assert.areEqual('Tuesday March 65', d.formatGmt('EEEE MMMM D'), '\'Tuesday March 65\' ;; d.formatGmt(\'EEEE MMMM D\')');
        Assert.areEqual('at 15h', d.formatGmt('\'at\' HH\'h\''), '\'at 15h\' ;; d.formatGmt(\'\\\'at\\\' HH\\\'h\\\'\')');
    }
}
