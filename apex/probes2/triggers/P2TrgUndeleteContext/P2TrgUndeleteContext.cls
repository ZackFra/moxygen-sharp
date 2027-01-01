@IsTest
private class P2TrgUndeleteContext {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x', NumberOfEmployees = 4);
        insert a;
        delete a;
        undelete a;
        Assert.isTrue(Trk.flag, 'Trk.flag');
        Assert.areEqual(4, Trk.calls, '4 ;; Trk.calls');
    }
}
