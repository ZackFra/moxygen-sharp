@IsTest
private class P2TrgBeforeInsertNoId {
    @IsTest
    static void check() {
        insert new Account(Name = 'a');
        Assert.isTrue(Trk.flag, 'Trk.flag');
    }
}
