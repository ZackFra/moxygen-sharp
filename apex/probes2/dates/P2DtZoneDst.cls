@IsTest
private class P2DtZoneDst {
    @IsTest
    static void check() {
        Datetime w = Datetime.newInstanceGmt(2024, 1, 15, 12, 0, 0);
        Datetime s = Datetime.newInstanceGmt(2024, 7, 15, 12, 0, 0);
        Assert.areEqual('07:00', w.format('HH:mm', 'America/New_York'), '\'07:00\' ;; w.format(\'HH:mm\', \'America/New_York\')');
        Assert.areEqual('08:00', s.format('HH:mm', 'America/New_York'), '\'08:00\' ;; s.format(\'HH:mm\', \'America/New_York\')');
        Assert.areEqual('17:30', w.format('HH:mm', 'Asia/Kolkata'), '\'17:30\' ;; w.format(\'HH:mm\', \'Asia/Kolkata\')');
    }
}
