@IsTest
private class P2TrgPartialToNull {
    @IsTest
    static void check() {
        Account a = new Account(Name = 'keep', Industry = 'Energy');
        insert a;
        update new Account(Id = a.Id, Industry = null);
        Assert.isTrue(Trk.flag, 'Trk.flag');
    }
}
