@IsTest
private class P2TrgAfterDeleteGone {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'x');
        insert a;
        delete a;
        Assert.isTrue(Trk.flag, 'Trk.flag');
    }
}
