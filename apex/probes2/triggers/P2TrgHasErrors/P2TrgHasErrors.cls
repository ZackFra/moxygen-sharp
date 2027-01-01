@IsTest
private class P2TrgHasErrors {
    @IsTest
    static void check() {
        Database.insert(new Account(Name = 'x'), false);
        Assert.isTrue(Trk.flag, 'Trk.flag');
    }
}
