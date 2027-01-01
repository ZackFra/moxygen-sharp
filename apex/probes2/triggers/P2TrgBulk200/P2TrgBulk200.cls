@IsTest
private class P2TrgBulk200 {
    @IsTest
    static void check() {
        List<Account> rows = new List<Account>();
        for (Integer i = 0; i < 200; i++) rows.add(new Account(Name = 'B' + i));
        insert rows;
        Assert.areEqual(1, Trk.calls, '1 ;; Trk.calls');
    }
}
