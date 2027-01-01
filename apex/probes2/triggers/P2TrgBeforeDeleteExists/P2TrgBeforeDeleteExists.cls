@IsTest
private class P2TrgBeforeDeleteExists {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        delete a;
        Assert.areEqual(1, Trk.calls, '1 ;; Trk.calls');
    }
}
