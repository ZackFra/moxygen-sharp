@IsTest
private class P2TrgUpsert {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        Trk.calls = 0;
        Trk.log.clear();
        upsert new List<Account>{a, new Account(Name = 'y')};
        Assert.isTrue(Trk.log.contains('BEFORE_INSERT'), 'Trk.log.contains(\'BEFORE_INSERT\')');
        Assert.isTrue(Trk.log.contains('BEFORE_UPDATE'), 'Trk.log.contains(\'BEFORE_UPDATE\')');
        Assert.areEqual(2, Trk.calls, '2 ;; Trk.calls');
    }
}
